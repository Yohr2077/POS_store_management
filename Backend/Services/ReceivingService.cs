using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Backend.Data;
using Backend.DTOs.Common;
using Backend.DTOs.Receivings;
using Backend.Models;
using Backend.Repositories;

namespace Backend.Services;

public sealed class ReceivingService(
    AppDbContext dbContext,
    IPurchasingRepository repository,
    ICatalogRepository catalogRepository,
    IInventoryRepository inventoryRepository,
    TimeProvider timeProvider) : IReceivingService
{
    private const int MaxReceivingAllocationCount = 200;
    private const int MaxLotCodeLength = 100;
    private const decimal MaxQuantity = 999999999999999.999m;
    private static readonly TimeZoneInfo StoreTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public async Task<PageResponse<ReceivingListItemResponse>> GetReceivingsPageAsync(
        int page,
        int pageSize,
        string? status,
        CancellationToken cancellationToken)
    {
        var (items, totalCount) = await repository.GetReceivingsPageAsync(
            (page - 1) * pageSize,
            pageSize,
            status,
            cancellationToken);

        return new PageResponse<ReceivingListItemResponse>(
            items.Select(ToListItemResponse).ToArray(),
            page,
            pageSize,
            totalCount,
            (int)Math.Ceiling(totalCount / (double)pageSize));
    }

    public async Task<ReceivingResponse?> GetReceivingByIdAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        var receiving = await repository.GetReceivingReadOnlyAsync(
            receivingId,
            cancellationToken);
        return receiving is null ? null : ToResponse(receiving);
    }

    public async Task<PurchasingResult<ReceivingResponse>> CreateReceivingAsync(
        Guid purchaseId,
        CreateReceivingRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        if (purchaseId == Guid.Empty
            || actorUserId == Guid.Empty
            || !AreReceivingLinesValid(request.Lines))
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidRequest);
        }

        // Locking protocol: read Product -> Category outside the transaction (no locks
        // survive the read) only to learn which Categories to lock first.
        var preview = await repository.GetPurchaseReadOnlyAsync(purchaseId, cancellationToken);
        if (preview is null)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.NotFound);
        }

        var preReadCategories = await ReadProductCategoriesAsync(
            preview.Lines,
            cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await repository.LockPurchaseForUpdateAsync(purchaseId, cancellationToken);
        await LockPreReadCategoriesAsync(preReadCategories, cancellationToken);
        var purchase = await repository.GetPurchaseForUpdateAsync(
            purchaseId,
            cancellationToken);

        if (purchase is null)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.NotFound);
        }

        if (purchase.Status != PurchaseStatuses.Draft)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidState);
        }

        if (HasActiveReceiving(purchase))
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }

        var linesResult = await BuildReceivingLinesAsync(
            purchase,
            request.Lines,
            preReadCategories,
            cancellationToken);
        if (linesResult.Error != PurchasingError.None)
        {
            return PurchasingResult<ReceivingResponse>.Failure(linesResult.Error);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var receiving = new Receiving
        {
            ReceivingId = Guid.NewGuid(),
            PurchaseId = purchase.PurchaseId,
            PurchaseOrder = purchase,
            Status = ReceivingStatuses.Draft,
            CreatedAt = now,
            CreatedBy = actorUserId,
            Version = Guid.NewGuid(),
            Lines = linesResult.Value!
        };

        foreach (var line in receiving.Lines)
        {
            line.ReceivingId = receiving.ReceivingId;
            line.Receiving = receiving;
        }

        purchase.Version = Guid.NewGuid();
        repository.Add(receiving);

        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PurchasingResult<ReceivingResponse>.Success(ToResponse(receiving));
        }
        catch (DbUpdateConcurrencyException)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }
        catch (DbUpdateException exception) when (
            SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }
    }

    public async Task<PurchasingResult<ReceivingResponse>> UpdateReceivingAsync(
        Guid receivingId,
        UpdateReceivingRequest request,
        CancellationToken cancellationToken)
    {
        if (receivingId == Guid.Empty || !AreReceivingLinesValid(request.Lines))
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidRequest);
        }

        var initialReceiving = await repository.GetReceivingReadOnlyAsync(
            receivingId,
            cancellationToken);
        if (initialReceiving is null)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.NotFound);
        }

        var preReadCategories = await ReadProductCategoriesAsync(
            initialReceiving.PurchaseOrder.Lines,
            cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        await repository.LockPurchaseForUpdateAsync(
            initialReceiving.PurchaseId,
            cancellationToken);
        await repository.LockReceivingForUpdateAsync(receivingId, cancellationToken);
        await LockPreReadCategoriesAsync(preReadCategories, cancellationToken);

        var receiving = await repository.GetReceivingForUpdateAsync(
            receivingId,
            cancellationToken);
        if (receiving is null)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.NotFound);
        }

        if (receiving.PurchaseId != initialReceiving.PurchaseId)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }

        var purchase = receiving.PurchaseOrder;
        if (receiving.Status != ReceivingStatuses.Draft
            || purchase.Status != PurchaseStatuses.Draft)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidState);
        }

        var linesResult = await BuildReceivingLinesAsync(
            purchase,
            request.Lines,
            preReadCategories,
            cancellationToken);
        if (linesResult.Error != PurchasingError.None)
        {
            return PurchasingResult<ReceivingResponse>.Failure(linesResult.Error);
        }

        var unmatchedExistingLines = receiving.Lines.ToList();
        foreach (var requestedLine in linesResult.Value!)
        {
            var existingLine = unmatchedExistingLines.FirstOrDefault(
                line => line.PurchaseLineId == requestedLine.PurchaseLineId
                    && line.LotId == requestedLine.LotId);
            if (existingLine is not null)
            {
                existingLine.ReceivedQuantity = requestedLine.ReceivedQuantity;
                unmatchedExistingLines.Remove(existingLine);
                continue;
            }

            requestedLine.ReceivingId = receiving.ReceivingId;
            requestedLine.Receiving = receiving;
            receiving.Lines.Add(requestedLine);
        }

        if (unmatchedExistingLines.Count > 0)
        {
            repository.RemoveRange(unmatchedExistingLines);
            foreach (var line in unmatchedExistingLines)
            {
                receiving.Lines.Remove(line);
            }
        }

        receiving.Version = Guid.NewGuid();

        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PurchasingResult<ReceivingResponse>.Success(ToResponse(receiving));
        }
        catch (DbUpdateConcurrencyException)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }
        catch (DbUpdateException exception) when (
            SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }
    }

    public async Task<PurchasingResult<ReceivingResponse>> CancelDraftReceivingAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        var result = await GetReceivingAndLockPurchaseAsync(receivingId, cancellationToken);
        if (result.Error != PurchasingError.None)
        {
            return PurchasingResult<ReceivingResponse>.Failure(result.Error);
        }

        var (receiving, transaction) = result.Value!;
        await using (transaction)
        {
            if (receiving.Status != ReceivingStatuses.Draft
                || receiving.PurchaseOrder.Status != PurchaseStatuses.Draft)
            {
                return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidState);
            }

            if (await HasStockMovementsAsync(receiving.ReceivingId, cancellationToken))
            {
                return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
            }

            receiving.Status = ReceivingStatuses.Cancelled;
            receiving.Version = Guid.NewGuid();

            try
            {
                await repository.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return PurchasingResult<ReceivingResponse>.Success(ToResponse(receiving));
            }
            catch (DbUpdateConcurrencyException)
            {
                return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
            }
        }
    }

    public async Task<PurchasingResult<ReceivingResponse>> CancelZeroReceiptAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        var result = await GetReceivingAndLockPurchaseAsync(receivingId, cancellationToken);
        if (result.Error != PurchasingError.None)
        {
            return PurchasingResult<ReceivingResponse>.Failure(result.Error);
        }

        var (receiving, transaction) = result.Value!;
        await using (transaction)
        {
            var purchase = receiving.PurchaseOrder;
            if (receiving.Status != ReceivingStatuses.Draft
                || purchase.Status != PurchaseStatuses.Draft)
            {
                return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidState);
            }

            if (receiving.Lines.Sum(line => line.ReceivedQuantity) != 0m)
            {
                return PurchasingResult<ReceivingResponse>.Failure(
                    PurchasingError.ZeroReceiptHasPositiveQuantity);
            }

            if (await HasStockMovementsAsync(receiving.ReceivingId, cancellationToken))
            {
                return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
            }

            var now = timeProvider.GetUtcNow().UtcDateTime;
            receiving.Status = ReceivingStatuses.Cancelled;
            receiving.Version = Guid.NewGuid();
            purchase.Status = PurchaseStatuses.Cancelled;
            purchase.Version = Guid.NewGuid();

            try
            {
                await repository.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return PurchasingResult<ReceivingResponse>.Success(ToResponse(receiving));
            }
            catch (DbUpdateConcurrencyException)
            {
                return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
            }
        }
    }

    /// <summary>
    /// Confirms a draft receiving atomically and adds the received quantities to
    /// per-lot Inventory rows with one StockMovement per lot.
    ///
    /// Lock order (shared with CategoryService/ProductService, never inverted):
    /// Purchase -> Receiving -> Category (ascending id) -> child reads (READCOMMITTEDLOCK on
    /// SQL Server) -> Product reads -> Inventory ranges (ascending ProductId).
    /// Categories are locked before any child-table read so that same-Category requests
    /// serialize before holding locks that the winner later needs (Task 2C-06E). Product-to-Category mapping is read
    /// before the transaction only to know which Categories to lock; it is read again
    /// under the Category locks and the request fails with Conflict if it changed.
    /// InventoryLot rows are immutable after creation (ExpiryDate is never updated),
    /// so they need no lock of their own.
    /// </summary>
    public async Task<PurchasingResult<ReceivingResponse>> ConfirmReceivingAsync(
        Guid receivingId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        if (receivingId == Guid.Empty || actorUserId == Guid.Empty)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidRequest);
        }

        var initialReceiving = await repository.GetReceivingReadOnlyAsync(
            receivingId,
            cancellationToken);
        if (initialReceiving is null)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.NotFound);
        }

        var productIds = initialReceiving.PurchaseOrder.Lines
            .Select(line => line.ProductId)
            .Distinct()
            .Order()
            .ToArray();
        var initialProductCategories = await catalogRepository.GetProductCategoryIdsAsync(
            productIds,
            cancellationToken);
        if (initialProductCategories.Count != productIds.Length)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        await repository.LockPurchaseForUpdateAsync(
            initialReceiving.PurchaseId,
            cancellationToken);
        await repository.LockReceivingForUpdateAsync(receivingId, cancellationToken);
        await LockPreReadCategoriesAsync(initialProductCategories, cancellationToken);

        var receiving = await repository.GetReceivingForUpdateAsync(
            receivingId,
            cancellationToken);
        if (receiving is null)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.NotFound);
        }

        if (receiving.PurchaseId != initialReceiving.PurchaseId)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }

        var purchase = receiving.PurchaseOrder;
        if (receiving.Status != ReceivingStatuses.Draft
            || purchase.Status != PurchaseStatuses.Draft)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.InvalidState);
        }

        if (!AreStoredLinesValid(receiving, purchase))
        {
            return PurchasingResult<ReceivingResponse>.Failure(
                PurchasingError.MissingLotAllocation);
        }

        // Conditions that changed after the draft was accepted are conflicts (409).
        if (receiving.Lines.Any(
            line => line.InventoryLot!.ExpiryDate is DateOnly expiryDate
                && expiryDate < GetStoreDate()))
        {
            return PurchasingResult<ReceivingResponse>.Failure(
                PurchasingError.LotExpiryDatePassed);
        }

        if (receiving.Lines.Sum(line => line.ReceivedQuantity) == 0m)
        {
            return PurchasingResult<ReceivingResponse>.Failure(
                PurchasingError.ZeroReceiptRequiresCancellation);
        }

        if (await HasStockMovementsAsync(receiving.ReceivingId, cancellationToken))
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }

        var policyResult = await VerifyMappingAndReadExpiryPoliciesAsync(
            initialProductCategories,
            productIds,
            cancellationToken);
        if (policyResult.Error != PurchasingError.None)
        {
            return PurchasingResult<ReceivingResponse>.Failure(policyResult.Error);
        }

        var expiryPolicies = policyResult.Value!;
        var positiveLines = receiving.Lines
            .Where(line => line.ReceivedQuantity > 0m)
            .ToArray();
        if (positiveLines.Any(
            line => expiryPolicies[line.PurchaseOrderLine.ProductId]
                && line.InventoryLot!.ExpiryDate is null))
        {
            return PurchasingResult<ReceivingResponse>.Failure(
                PurchasingError.ExpiryPolicyChanged);
        }

        var receivedByLot = positiveLines
            .GroupBy(line => line.InventoryLot!)
            .Select(group => (Lot: group.Key, Quantity: group.Sum(line => line.ReceivedQuantity)))
            .OrderBy(item => item.Lot.ProductId)
            .ThenBy(item => item.Lot.LotId)
            .ToArray();
        var lockedProductIds = receivedByLot
            .Select(item => item.Lot.ProductId)
            .Distinct()
            .Order()
            .ToArray();

        await inventoryRepository.LockInventoriesForUpdateAsync(
            lockedProductIds,
            cancellationToken);
        var inventoryByLot = (await inventoryRepository.GetLotInventoriesByProductIdsAsync(
                lockedProductIds,
                cancellationToken))
            .Where(item => item.LotId is not null)
            .ToDictionary(item => item.LotId!.Value);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var (lot, quantity) in receivedByLot)
        {
            if (inventoryByLot.TryGetValue(lot.LotId, out var inventory))
            {
                if (inventory.QuantityOnHand + quantity > MaxQuantity)
                {
                    return PurchasingResult<ReceivingResponse>.Failure(
                        PurchasingError.Conflict);
                }

                inventory.QuantityOnHand += quantity;
                inventory.UpdatedAt = now;
                inventory.Version = Guid.NewGuid();
            }
            else
            {
                inventoryRepository.Add(new Inventory
                {
                    InventoryId = Guid.NewGuid(),
                    ProductId = lot.ProductId,
                    LotId = lot.LotId,
                    QuantityOnHand = quantity,
                    UpdatedAt = now
                });
            }

            inventoryRepository.Add(new StockMovement
            {
                StockMovementId = Guid.NewGuid(),
                ProductId = lot.ProductId,
                MovementType = StockMovementTypes.Receipt,
                ReceivingId = receiving.ReceivingId,
                LotId = lot.LotId,
                QuantityChange = quantity,
                CreatedAt = now,
                CreatedBy = actorUserId
            });
        }

        receiving.Status = ReceivingStatuses.Confirmed;
        receiving.ConfirmedAt = now;
        receiving.ConfirmedBy = actorUserId;
        receiving.Version = Guid.NewGuid();
        purchase.Status = PurchaseStatuses.Received;
        purchase.Version = Guid.NewGuid();

        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PurchasingResult<ReceivingResponse>.Success(ToResponse(receiving));
        }
        catch (DbUpdateConcurrencyException)
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }
        catch (DbUpdateException exception) when (
            SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return PurchasingResult<ReceivingResponse>.Failure(PurchasingError.Conflict);
        }
    }

    /// <summary>
    /// Reads Product -> Category for the purchase's products. Must be called before the
    /// transaction starts so that no Product lock is held while Category locks are taken.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, Guid>> ReadProductCategoriesAsync(
        IEnumerable<PurchaseOrderLine> purchaseLines,
        CancellationToken cancellationToken)
    {
        var productIds = purchaseLines
            .Select(line => line.ProductId)
            .Distinct()
            .Order()
            .ToArray();
        return await catalogRepository.GetProductCategoryIdsAsync(productIds, cancellationToken);
    }

    /// <summary>
    /// Category step of the Create/Update/Confirm locking protocol, run right after the
    /// purchase/receiving U locks and before any child-table read. Locks every Category
    /// found by the pre-transaction Product -> Category read, ascending by id, so that
    /// requests for products of the same Category serialize before taking other locks.
    /// </summary>
    private Task LockPreReadCategoriesAsync(
        IReadOnlyDictionary<Guid, Guid> preReadCategories,
        CancellationToken cancellationToken)
    {
        return catalogRepository.LockCategoriesForExpiryPolicyAsync(
            preReadCategories.Values.Distinct().Order().ToArray(),
            cancellationToken);
    }

    /// <summary>
    /// Re-reads Product -> Category under the Category locks taken by
    /// <see cref="LockPreReadCategoriesAsync"/> and returns the expiry policies. A changed
    /// mapping, or a product that was not part of the pre-read (and therefore whose
    /// Category is not locked), is a Conflict (409). The pre-read is never trusted as the
    /// final answer.
    /// </summary>
    private async Task<PurchasingResult<IReadOnlyDictionary<Guid, bool>>>
        VerifyMappingAndReadExpiryPoliciesAsync(
            IReadOnlyDictionary<Guid, Guid> preReadCategories,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken)
    {
        if (productIds.Any(productId => !preReadCategories.ContainsKey(productId)))
        {
            return PurchasingResult<IReadOnlyDictionary<Guid, bool>>.Failure(
                PurchasingError.Conflict);
        }

        var expected = productIds.ToDictionary(
            productId => productId,
            productId => preReadCategories[productId]);
        var current = await catalogRepository.GetProductCategoryIdsAsync(
            productIds,
            cancellationToken);
        if (!SameMappings(expected, current))
        {
            return PurchasingResult<IReadOnlyDictionary<Guid, bool>>.Failure(
                PurchasingError.Conflict);
        }

        var policies = await catalogRepository.GetProductExpiryPoliciesAsync(
            productIds,
            cancellationToken);
        return policies.Count == productIds.Count
            ? PurchasingResult<IReadOnlyDictionary<Guid, bool>>.Success(policies)
            : PurchasingResult<IReadOnlyDictionary<Guid, bool>>.Failure(
                PurchasingError.Conflict);
    }
    private async Task<PurchasingResult<List<ReceivingLine>>> BuildReceivingLinesAsync(
        PurchaseOrder purchase,
        IReadOnlyList<ReceivingLineRequest> requestedLines,
        IReadOnlyDictionary<Guid, Guid> preReadCategories,
        CancellationToken cancellationToken)
    {
        var purchaseLines = purchase.Lines.ToDictionary(line => line.PurchaseLineId);
        var totalsByPurchaseLine = new Dictionary<Guid, decimal>();
        if (requestedLines.Any(line => !purchaseLines.ContainsKey(line.PurchaseLineId)))
        {
            return PurchasingResult<List<ReceivingLine>>.Failure(
                PurchasingError.InvalidRequest);
        }

        var positiveQuantityLines = requestedLines
            .Where(line => line.ActualReceivedQuantity > 0m)
            .ToArray();
        foreach (var requestedLine in positiveQuantityLines)
        {
            var purchaseLine = purchaseLines[requestedLine.PurchaseLineId];
            var newTotal = totalsByPurchaseLine.GetValueOrDefault(requestedLine.PurchaseLineId)
                + requestedLine.ActualReceivedQuantity;
            if (newTotal > purchaseLine.OrderedQuantity)
            {
                return PurchasingResult<List<ReceivingLine>>.Failure(
                    PurchasingError.InvalidRequest);
            }

            totalsByPurchaseLine[requestedLine.PurchaseLineId] = newTotal;
        }

        if (positiveQuantityLines.Length == 0)
        {
            return PurchasingResult<List<ReceivingLine>>.Success([]);
        }

        var productIds = positiveQuantityLines
            .Select(line => purchaseLines[line.PurchaseLineId].ProductId)
            .Distinct()
            .Order()
            .ToArray();
        var policyResult = await VerifyMappingAndReadExpiryPoliciesAsync(
            preReadCategories,
            productIds,
            cancellationToken);
        if (policyResult.Error != PurchasingError.None)
        {
            return PurchasingResult<List<ReceivingLine>>.Failure(policyResult.Error);
        }

        var expiryPolicies = policyResult.Value!;
        var today = GetStoreDate();
        foreach (var requestedLine in positiveQuantityLines)
        {
            var productId = purchaseLines[requestedLine.PurchaseLineId].ProductId;
            if (expiryPolicies[productId] && requestedLine.ExpiryDate is null)
            {
                return PurchasingResult<List<ReceivingLine>>.Failure(
                    PurchasingError.InvalidRequest);
            }

            if (requestedLine.ExpiryDate is DateOnly expiryDate && expiryDate < today)
            {
                return PurchasingResult<List<ReceivingLine>>.Failure(
                    PurchasingError.InvalidRequest);
            }
        }

        var result = new ReceivingLine[positiveQuantityLines.Length];
        var lotsByProductAndCode = new Dictionary<string, InventoryLot>(
            StringComparer.OrdinalIgnoreCase);
        var lockOrder = Enumerable.Range(0, positiveQuantityLines.Length)
            .OrderBy(index => purchaseLines[positiveQuantityLines[index].PurchaseLineId].ProductId)
            .ThenBy(
                index => positiveQuantityLines[index].LotCode.Trim(),
                StringComparer.OrdinalIgnoreCase)
            .ThenBy(index => positiveQuantityLines[index].PurchaseLineId)
            .ToArray();

        foreach (var index in lockOrder)
        {
            var requestedLine = positiveQuantityLines[index];
            var purchaseLine = purchaseLines[requestedLine.PurchaseLineId];
            var lotCode = requestedLine.LotCode.Trim();
            var lotKey = string.Concat(
                purchaseLine.ProductId.ToString("N", CultureInfo.InvariantCulture),
                "\u001f",
                lotCode);
            if (!lotsByProductAndCode.TryGetValue(lotKey, out var lot))
            {
                lot = await FindOrCreateLotAsync(
                    purchaseLine.ProductId,
                    purchase.SupplierId,
                    lotCode,
                    requestedLine.ExpiryDate,
                    cancellationToken);

                if (lot.ExpiryDate != requestedLine.ExpiryDate)
                {
                    return PurchasingResult<List<ReceivingLine>>.Failure(
                        PurchasingError.LotExpiryMismatch);
                }

                lotsByProductAndCode.Add(lotKey, lot);
            }
            else if (lot.ExpiryDate != requestedLine.ExpiryDate)
            {
                return PurchasingResult<List<ReceivingLine>>.Failure(
                    PurchasingError.LotExpiryMismatch);
            }

            result[index] = new ReceivingLine
            {
                ReceivingLineId = Guid.NewGuid(),
                PurchaseLineId = purchaseLine.PurchaseLineId,
                PurchaseOrderLine = purchaseLine,
                LotId = lot.LotId,
                InventoryLot = lot,
                ReceivedQuantity = requestedLine.ActualReceivedQuantity
            };
        }

        return PurchasingResult<List<ReceivingLine>>.Success(result.ToList());
    }

    /// <summary>
    /// Returns the existing lot, or inserts a new one. The insert is saved on its own,
    /// inside the caller's transaction, so a unique violation on the lot identity index
    /// affects only that insert (EF Core wraps SaveChanges in a savepoint when a user
    /// transaction is active). Only that specific violation is treated as a lost race:
    /// the lot is read once more and reused. Any other failure, or a lot that still
    /// cannot be found, rethrows the original exception. There is no retry loop.
    /// </summary>
    private async Task<InventoryLot> FindOrCreateLotAsync(
        Guid productId,
        Guid supplierId,
        string lotCode,
        DateOnly? expiryDate,
        CancellationToken cancellationToken)
    {
        var existing = await repository.GetInventoryLotForUpdateAsync(
            productId,
            supplierId,
            lotCode,
            cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var newLot = new InventoryLot
        {
            LotId = Guid.NewGuid(),
            ProductId = productId,
            SupplierId = supplierId,
            LotCode = lotCode,
            ExpiryDate = expiryDate,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };
        repository.Add(newLot);

        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            return newLot;
        }
        catch (DbUpdateException exception)
            when (repository.IsInventoryLotIdentityViolation(exception))
        {
            repository.Detach(newLot);
            var winner = await repository.GetInventoryLotForUpdateAsync(
                productId,
                supplierId,
                lotCode,
                cancellationToken);
            if (winner is null)
            {
                throw;
            }

            return winner;
        }
    }

    private async Task<PurchasingResult<(Receiving Receiving, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction Transaction)>>
        GetReceivingAndLockPurchaseAsync(
            Guid receivingId,
            CancellationToken cancellationToken)
    {
        if (receivingId == Guid.Empty)
        {
            return PurchasingResult<(Receiving, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)>
                .Failure(PurchasingError.InvalidRequest);
        }

        var initialReceiving = await repository.GetReceivingReadOnlyAsync(
            receivingId,
            cancellationToken);
        if (initialReceiving is null)
        {
            return PurchasingResult<(Receiving, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)>
                .Failure(PurchasingError.NotFound);
        }

        var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await repository.LockPurchaseForUpdateAsync(
            initialReceiving.PurchaseId,
            cancellationToken);
        await repository.LockReceivingForUpdateAsync(receivingId, cancellationToken);

        var receiving = await repository.GetReceivingForUpdateAsync(
            receivingId,
            cancellationToken);
        if (receiving is null)
        {
            await transaction.DisposeAsync();
            return PurchasingResult<(Receiving, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)>
                .Failure(PurchasingError.NotFound);
        }

        if (receiving.PurchaseId != initialReceiving.PurchaseId)
        {
            await transaction.DisposeAsync();
            return PurchasingResult<(Receiving, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)>
                .Failure(PurchasingError.Conflict);
        }

        return PurchasingResult<(Receiving, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)>
            .Success((receiving, transaction));
    }

    private async Task<bool> HasStockMovementsAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        return await repository.HasMovementsForReceivingAsync(receivingId, cancellationToken);
    }

    private bool AreReceivingLinesValid(IReadOnlyList<ReceivingLineRequest>? lines)
    {
        if (lines is null || lines.Count > MaxReceivingAllocationCount)
        {
            return false;
        }

        var allocationKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            if (line is null
                || line.PurchaseLineId == Guid.Empty
                || line.ActualReceivedQuantity < 0m
                || line.ActualReceivedQuantity > MaxQuantity
                || string.IsNullOrWhiteSpace(line.LotCode)
                || line.LotCode.Trim().Length > MaxLotCodeLength)
            {
                return false;
            }

            var key = string.Concat(
                line.PurchaseLineId.ToString("N", CultureInfo.InvariantCulture),
                "\u001f",
                line.LotCode.Trim());
            if (!allocationKeys.Add(key))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreStoredLinesValid(Receiving receiving, PurchaseOrder purchase)
    {
        var purchaseLines = purchase.Lines.ToDictionary(line => line.PurchaseLineId);
        var totalsByPurchaseLine = new Dictionary<Guid, decimal>();

        foreach (var line in receiving.Lines)
        {
            if (!purchaseLines.TryGetValue(line.PurchaseLineId, out var purchaseLine)
                || line.ReceivedQuantity < 0m
                || line.LotId is null
                || line.InventoryLot is null
                || line.InventoryLot.ProductId != purchaseLine.ProductId
                || line.InventoryLot.SupplierId != purchase.SupplierId)
            {
                return false;
            }

            var newTotal = totalsByPurchaseLine.GetValueOrDefault(line.PurchaseLineId)
                + line.ReceivedQuantity;
            if (newTotal > purchaseLine.OrderedQuantity)
            {
                return false;
            }

            totalsByPurchaseLine[line.PurchaseLineId] = newTotal;
        }

        return true;
    }

    private static bool HasActiveReceiving(PurchaseOrder purchase)
    {
        return purchase.Receivings.Any(
            receiving => receiving.Status != ReceivingStatuses.Cancelled);
    }

    private DateOnly GetStoreDate()
    {
        var storeNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), StoreTimeZone);
        return DateOnly.FromDateTime(storeNow.DateTime);
    }

    private static bool SameMappings(
        IReadOnlyDictionary<Guid, Guid> left,
        IReadOnlyDictionary<Guid, Guid> right)
    {
        return left.Count == right.Count
            && left.OrderBy(pair => pair.Key).SequenceEqual(right.OrderBy(pair => pair.Key));
    }

    private static ReceivingListItemResponse ToListItemResponse(Receiving receiving)
    {
        return new ReceivingListItemResponse(
            receiving.ReceivingId,
            receiving.PurchaseId,
            receiving.PurchaseOrder.SupplierNameSnapshot,
            receiving.Status,
            receiving.CreatedAt,
            receiving.ConfirmedAt);
    }

    private static ReceivingResponse ToResponse(Receiving receiving)
    {
        return new ReceivingResponse(
            receiving.ReceivingId,
            receiving.PurchaseId,
            receiving.PurchaseOrder.SupplierNameSnapshot,
            receiving.Status,
            receiving.Lines
                .OrderBy(line => line.PurchaseOrderLine.SkuSnapshot, StringComparer.Ordinal)
                .ThenBy(
                    line => line.InventoryLot?.LotCode,
                    StringComparer.OrdinalIgnoreCase)
                .Select(line => new ReceivingLineResponse(
                    line.ReceivingLineId,
                    line.PurchaseLineId,
                    line.PurchaseOrderLine.ProductId,
                    line.PurchaseOrderLine.ProductNameSnapshot,
                    line.PurchaseOrderLine.SkuSnapshot,
                    line.PurchaseOrderLine.OrderedQuantity,
                    line.ReceivedQuantity,
                    line.InventoryLot?.LotCode,
                    line.InventoryLot?.ExpiryDate))
                .ToArray(),
            receiving.CreatedAt,
            receiving.CreatedBy,
            receiving.ConfirmedAt,
            receiving.ConfirmedBy);
    }
}
