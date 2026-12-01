using System.Data;
using Backend.Authorization;
using Backend.Data;
using Backend.DTOs.Common;
using Backend.DTOs.Sales;
using Backend.Models;
using Backend.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public sealed class SalesService(
    AppDbContext dbContext,
    ISalesRepository salesRepository,
    ICatalogRepository catalogRepository,
    IInventoryRepository inventoryRepository,
    TimeProvider timeProvider) : ISalesService
{
    private const int MaxCartLines = 200;
    private const decimal MaxQuantity = 999999999999999.999m;
    private const decimal MaxAmount = 9999999999999999.99m;
    private static readonly TimeZoneInfo StoreTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    /// <summary>
    /// Creates a COMPLETED sale, its single full payment, FEFO lot allocations, SALE stock
    /// movements and the Inventory deductions in one Serializable transaction.
    ///
    /// Lock order (a suffix of the protocol shared with Receiving, CategoryService and
    /// ProductService, never inverted): Category (ascending id, UPDLOCK+HOLDLOCK) ->
    /// Product reads -> Inventory ranges (ascending ProductId, UPDLOCK+HOLDLOCK).
    /// Product -> Category is read before the transaction only to know which Categories
    /// to lock; it is read again under the Category locks and a change is a Conflict.
    /// Locking the Category keeps RequiresExpiryDate stable while lots are allocated.
    /// InventoryLot rows are immutable after creation and need no lock of their own.
    /// </summary>
    public async Task<SalesResult<SalesOrderResponse>> CheckoutAsync(
        CheckoutRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        if (request is null || actorUserId == Guid.Empty)
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.InvalidRequest);
        }

        var paymentMethod = NormalizePaymentMethod(request.PaymentMethod);
        if (paymentMethod is null || !AreCartLinesValid(request.Lines))
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.InvalidRequest);
        }

        var actor = await salesRepository.GetActorAsync(actorUserId, cancellationToken);
        if (!IsActiveActor(actor))
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.InvalidActor);
        }

        var quantities = request.Lines.ToDictionary(line => line.ProductId, line => line.Quantity);
        var productIds = quantities.Keys.Order().ToArray();
        var preReadCategories = await catalogRepository.GetProductCategoryIdsAsync(
            productIds,
            cancellationToken);
        var missingProductId = productIds.FirstOrDefault(id => !preReadCategories.ContainsKey(id));
        if (missingProductId != Guid.Empty)
        {
            return SalesResult<SalesOrderResponse>.Failure(
                SalesError.ProductNotFound,
                missingProductId);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        await catalogRepository.LockCategoriesForExpiryPolicyAsync(
            preReadCategories.Values.Distinct().Order().ToArray(),
            cancellationToken);

        var products = (await salesRepository.GetProductsWithCategoryAsync(
                productIds,
                cancellationToken))
            .ToDictionary(product => product.ProductId);
        foreach (var productId in productIds)
        {
            if (!products.TryGetValue(productId, out var product))
            {
                return SalesResult<SalesOrderResponse>.Failure(
                    SalesError.ProductNotFound,
                    productId);
            }

            if (product.CategoryId != preReadCategories[productId])
            {
                return SalesResult<SalesOrderResponse>.Failure(SalesError.Conflict, productId);
            }

            if (!product.IsActive)
            {
                return SalesResult<SalesOrderResponse>.Failure(
                    SalesError.ProductInactive,
                    productId);
            }

            if (product.SellingPrice < 0m
                || product.SellingPrice > MaxAmount
                || !HasScale(product.SellingPrice, 2))
            {
                return SalesResult<SalesOrderResponse>.Failure(
                    SalesError.InvalidProductPrice,
                    productId);
            }
        }

        var lineTotals = new Dictionary<Guid, decimal>();
        var subtotal = 0m;
        foreach (var productId in productIds)
        {
            var price = products[productId].SellingPrice;
            var quantity = quantities[productId];
            if (price > 0m && quantity > MaxAmount / price)
            {
                return SalesResult<SalesOrderResponse>.Failure(SalesError.InvalidTotal, productId);
            }

            var lineTotal = CalculateLineTotal(quantity, price);
            if (lineTotal > MaxAmount - subtotal)
            {
                return SalesResult<SalesOrderResponse>.Failure(SalesError.InvalidTotal, productId);
            }

            lineTotals[productId] = lineTotal;
            subtotal += lineTotal;
        }

        // Payments.Amount must be positive (no free or credit sales).
        if (subtotal <= 0m)
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.InvalidTotal);
        }

        await inventoryRepository.LockInventoriesForUpdateAsync(productIds, cancellationToken);
        var inventories = await inventoryRepository.GetLotInventoriesByProductIdsAsync(
            productIds,
            cancellationToken);
        var lots = await salesRepository.GetLotsByIdsAsync(
            inventories.Select(inventory => inventory.LotId!.Value).Distinct().ToArray(),
            cancellationToken);
        var inventoryByLot = inventories
            .Where(inventory => lots.TryGetValue(inventory.LotId!.Value, out var lot)
                && lot.ProductId == inventory.ProductId)
            .ToDictionary(inventory => inventory.LotId!.Value);
        var today = GetStoreDate();

        var allocationsByProduct = new Dictionary<Guid, IReadOnlyList<FefoAllocation>>();
        foreach (var productId in productIds)
        {
            var stock = inventoryByLot.Values
                .Where(inventory => inventory.ProductId == productId)
                .Select(inventory =>
                {
                    var lot = lots[inventory.LotId!.Value];
                    return new FefoLotStock(
                        lot.LotId,
                        lot.ExpiryDate,
                        lot.CreatedAt,
                        inventory.QuantityOnHand);
                });
            var allocations = FefoAllocator.Allocate(
                stock,
                quantities[productId],
                today,
                products[productId].Category.RequiresExpiryDate);
            if (allocations is null)
            {
                return SalesResult<SalesOrderResponse>.Failure(
                    SalesError.InsufficientStock,
                    productId);
            }

            allocationsByProduct[productId] = allocations;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var order = new SalesOrder
        {
            SalesOrderId = Guid.NewGuid(),
            OrderCode = CreateOrderCode(),
            EmployeeId = actor!.EmployeeId,
            CreatedAt = now,
            Subtotal = subtotal,
            TotalAmount = subtotal,
            Status = SalesOrderStatuses.Completed
        };

        foreach (var productId in productIds)
        {
            var product = products[productId];
            var line = new SalesOrderLine
            {
                SalesOrderLineId = Guid.NewGuid(),
                SalesOrderId = order.SalesOrderId,
                ProductId = productId,
                SkuSnapshot = product.Sku,
                ProductNameSnapshot = product.Name,
                UnitNameSnapshot = product.UnitName,
                Quantity = quantities[productId],
                UnitPrice = product.SellingPrice,
                LineTotal = lineTotals[productId]
            };

            foreach (var allocation in allocationsByProduct[productId])
            {
                line.LotAllocations.Add(new SalesOrderLineLot
                {
                    SalesOrderLineLotId = Guid.NewGuid(),
                    SalesOrderLineId = line.SalesOrderLineId,
                    LotId = allocation.LotId,
                    Quantity = allocation.Quantity
                });

                // Inventory.QuantityOnHand is the only stored balance; the StockMovement
                // below is an immutable ledger entry and is never applied to stock again.
                var inventory = inventoryByLot[allocation.LotId];
                if (inventory.QuantityOnHand < allocation.Quantity)
                {
                    return SalesResult<SalesOrderResponse>.Failure(SalesError.Conflict, productId);
                }

                inventory.QuantityOnHand -= allocation.Quantity;
                inventory.UpdatedAt = now;
                inventory.Version = Guid.NewGuid();

                inventoryRepository.Add(new StockMovement
                {
                    StockMovementId = Guid.NewGuid(),
                    ProductId = productId,
                    MovementType = StockMovementTypes.Sale,
                    ReceivingId = null,
                    SalesOrderId = order.SalesOrderId,
                    LotId = allocation.LotId,
                    QuantityChange = allocation.Quantity,
                    CreatedAt = now,
                    CreatedBy = actorUserId
                });
            }

            order.Lines.Add(line);
        }

        order.Payment = new Payment
        {
            PaymentId = Guid.NewGuid(),
            SalesOrderId = order.SalesOrderId,
            PaymentMethod = paymentMethod,
            Amount = order.TotalAmount,
            PaidAt = now,
            ConfirmedByEmployeeId = actor.EmployeeId
        };
        salesRepository.Add(order);

        try
        {
            await salesRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.Conflict);
        }
        catch (DbUpdateException exception) when (
            SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.Conflict);
        }

        return SalesResult<SalesOrderResponse>.Success(
            ToResponse(order, actor.EmployeeName, lots));
    }

    public async Task<SalesResult<PageResponse<SalesOrderListItemResponse>>> GetSalesOrdersPageAsync(
        Guid actorUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var actor = await salesRepository.GetActorAsync(actorUserId, cancellationToken);
        if (!IsActiveActor(actor))
        {
            return SalesResult<PageResponse<SalesOrderListItemResponse>>.Failure(
                SalesError.InvalidActor);
        }

        var (items, totalItems) = await salesRepository.GetSalesOrdersPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            CanViewAllSales(actor!) ? null : actor!.EmployeeId,
            cancellationToken);
        var names = await salesRepository.GetEmployeeNamesAsync(
            items.Select(order => order.EmployeeId).Distinct().ToArray(),
            cancellationToken);
        var responses = items
            .Select(order => new SalesOrderListItemResponse(
                order.SalesOrderId,
                order.OrderCode,
                order.EmployeeId,
                names.GetValueOrDefault(order.EmployeeId),
                ToUtc(order.CreatedAt),
                order.TotalAmount,
                order.Status,
                order.Payment?.PaymentMethod))
            .ToArray();
        return SalesResult<PageResponse<SalesOrderListItemResponse>>.Success(
            CreatePage(responses, page, pageSize, totalItems));
    }

    public async Task<SalesResult<SalesOrderResponse>> GetSalesOrderAsync(
        Guid actorUserId,
        Guid salesOrderId,
        CancellationToken cancellationToken)
    {
        var actor = await salesRepository.GetActorAsync(actorUserId, cancellationToken);
        if (!IsActiveActor(actor))
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.InvalidActor);
        }

        var order = await salesRepository.GetSalesOrderAsync(salesOrderId, cancellationToken);
        // Another cashier's order is reported as not found so its existence is not revealed.
        if (order is null || (!CanViewAllSales(actor!) && order.EmployeeId != actor!.EmployeeId))
        {
            return SalesResult<SalesOrderResponse>.Failure(SalesError.NotFound);
        }

        var names = await salesRepository.GetEmployeeNamesAsync(
            [order.EmployeeId],
            cancellationToken);
        var lots = order.Lines
            .SelectMany(line => line.LotAllocations)
            .Select(allocation => allocation.InventoryLot)
            .DistinctBy(lot => lot.LotId)
            .ToDictionary(lot => lot.LotId);
        return SalesResult<SalesOrderResponse>.Success(
            ToResponse(order, names.GetValueOrDefault(order.EmployeeId), lots));
    }

    public async Task<PageResponse<PosProductResponse>> GetPosProductsPageAsync(
        int page,
        int pageSize,
        string? search,
        string? barcode,
        CancellationToken cancellationToken)
    {
        var (items, totalItems) = await salesRepository.GetPosProductsPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim(),
            cancellationToken);
        var today = GetStoreDate();
        var responses = items
            .Select(item => new PosProductResponse(
                item.Product.ProductId,
                item.Product.Sku,
                item.Product.Barcode,
                item.Product.Name,
                item.Product.Category.Name,
                item.Product.UnitName,
                item.Product.SellingPrice,
                FefoAllocator.GetAvailableQuantity(
                    item.LotRows
                        .Where(row => row.InventoryLot is not null
                            && row.InventoryLot.ProductId == row.ProductId)
                        .Select(row => new FefoLotStock(
                            row.InventoryLot!.LotId,
                            row.InventoryLot.ExpiryDate,
                            row.InventoryLot.CreatedAt,
                            row.QuantityOnHand)),
                    today,
                    item.Product.Category.RequiresExpiryDate)))
            .ToArray();
        return CreatePage(responses, page, pageSize, totalItems);
    }

    /// <summary>OrderCode format: BM- followed by 32 lowercase hex digits (35 characters).</summary>
    public static string CreateOrderCode() => $"BM-{Guid.NewGuid():N}";

    /// <summary>Same rounding rule as purchase line totals: 2 decimals, midpoint away from zero.</summary>
    public static decimal CalculateLineTotal(decimal quantity, decimal unitPrice)
    {
        return decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);
    }

    private static bool IsActiveActor(SalesActor? actor)
    {
        return actor is { UserIsActive: true, EmployeeIsActive: true }
            && actor.EmployeeId != Guid.Empty;
    }

    private static bool CanViewAllSales(SalesActor actor)
    {
        // ADMIN has no POS/sales access (Task 8.5.13); only MANAGER sees every order.
        return actor.RoleCode is RoleAuthorizationPolicies.ManagerRole;
    }

    private static string? NormalizePaymentMethod(string? paymentMethod)
    {
        var normalized = paymentMethod?.Trim().ToUpperInvariant();
        return normalized is PaymentMethods.Cash or PaymentMethods.Qr ? normalized : null;
    }

    private static bool AreCartLinesValid(IReadOnlyList<CheckoutLineRequest>? lines)
    {
        if (lines is null || lines.Count == 0 || lines.Count > MaxCartLines)
        {
            return false;
        }

        var productIds = new HashSet<Guid>();
        foreach (var line in lines)
        {
            if (line is null
                || line.ProductId == Guid.Empty
                || !productIds.Add(line.ProductId)
                || line.Quantity <= 0m
                || line.Quantity > MaxQuantity
                || !HasScale(line.Quantity, 3))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasScale(decimal value, int scale)
    {
        return value == decimal.Round(value, scale, MidpointRounding.AwayFromZero);
    }

    private DateOnly GetStoreDate()
    {
        var storeNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), StoreTimeZone);
        return DateOnly.FromDateTime(storeNow.DateTime);
    }

    private static DateTimeOffset ToUtc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static int GetSkip(int page, int pageSize)
    {
        return (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
    }

    private static PageResponse<T> CreatePage<T>(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalItems)
    {
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling((double)totalItems / pageSize);
        return new PageResponse<T>(items, page, pageSize, totalItems, totalPages);
    }

    private static SalesOrderResponse ToResponse(
        SalesOrder order,
        string? employeeName,
        IReadOnlyDictionary<Guid, InventoryLot> lots)
    {
        return new SalesOrderResponse(
            order.SalesOrderId,
            order.OrderCode,
            order.EmployeeId,
            employeeName,
            ToUtc(order.CreatedAt),
            order.Subtotal,
            order.TotalAmount,
            order.Status,
            order.Lines
                .OrderBy(line => line.SkuSnapshot, StringComparer.Ordinal)
                .ThenBy(line => line.SalesOrderLineId)
                .Select(line => new SalesOrderLineResponse(
                    line.SalesOrderLineId,
                    line.ProductId,
                    line.SkuSnapshot,
                    line.ProductNameSnapshot,
                    line.UnitNameSnapshot,
                    line.Quantity,
                    line.UnitPrice,
                    line.LineTotal,
                    // Same order as FEFO allocation: ExpiryDate (none last), CreatedAt, LotId.
                    line.LotAllocations
                        .Select(allocation => (
                            Allocation: allocation,
                            Lot: lots.GetValueOrDefault(allocation.LotId)))
                        .OrderBy(item => item.Lot?.ExpiryDate is null ? 1 : 0)
                        .ThenBy(item => item.Lot?.ExpiryDate)
                        .ThenBy(item => item.Lot?.CreatedAt)
                        .ThenBy(item => item.Allocation.LotId)
                        .Select(item => new SalesOrderLineLotResponse(
                            item.Allocation.LotId,
                            item.Lot?.LotCode,
                            item.Lot?.ExpiryDate,
                            item.Allocation.Quantity))
                        .ToArray()))
                .ToArray(),
            order.Payment is null
                ? null
                : new PaymentResponse(
                    order.Payment.PaymentId,
                    order.Payment.PaymentMethod,
                    order.Payment.Amount,
                    ToUtc(order.Payment.PaidAt),
                    order.Payment.ConfirmedByEmployeeId));
    }
}
