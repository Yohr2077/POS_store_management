using System.Data;
using Backend.Data;
using Backend.DTOs.Common;
using Backend.DTOs.Purchases;
using Backend.Models;
using Backend.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public sealed class PurchasingService(
    AppDbContext dbContext,
    IPurchasingRepository repository,
    TimeProvider timeProvider) : IPurchasingService
{
    private const decimal MaximumAmount = 9999999999999999.99m;
    private const decimal MaximumQuantity = 999999999999999.999m;

    public async Task<PageResponse<PurchaseListItemResponse>> GetPurchasesPageAsync(
        int page,
        int pageSize,
        string? search,
        string? status,
        CancellationToken cancellationToken)
    {
        var (items, totalItems) = await repository.GetPurchasesPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            search?.Trim(),
            status,
            cancellationToken);
        return CreatePage(
            items.Select(ToListItem).ToArray(),
            page,
            pageSize,
            totalItems);
    }

    public async Task<PurchaseResponse?> GetPurchaseByIdAsync(
        Guid purchaseId,
        CancellationToken cancellationToken)
    {
        var purchase = await repository.GetPurchaseReadOnlyAsync(
            purchaseId,
            cancellationToken);
        return purchase is null ? null : ToResponse(purchase);
    }

    public async Task<PurchasingResult<PurchaseResponse>> CreatePurchaseAsync(
        CreatePurchaseRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateLines(request.Lines);
        if (validationError is not null || request.SupplierId == Guid.Empty || actorUserId == Guid.Empty)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.InvalidRequest);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var supplier = await repository.GetSupplierByIdAsync(
            request.SupplierId,
            cancellationToken);
        if (supplier is null)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.NotFound);
        }

        if (!supplier.IsActive)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.InactiveSupplier);
        }

        var productsResult = await GetActiveProductsAsync(request.Lines, cancellationToken);
        if (productsResult.Error != PurchasingError.None)
        {
            return PurchasingResult<PurchaseResponse>.Failure(productsResult.Error);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var purchase = CreatePurchaseEntity(
            supplier,
            productsResult.Value!,
            request.Lines,
            actorUserId,
            now);

        repository.Add(purchase);
        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PurchasingResult<PurchaseResponse>.Success(ToResponse(purchase));
    }

    public async Task<PurchasingResult<PurchaseResponse>> UpdatePurchaseAsync(
        Guid purchaseId,
        UpdatePurchaseRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateLines(request.Lines);
        if (validationError is not null || request.SupplierId == Guid.Empty)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.InvalidRequest);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await repository.LockPurchaseForUpdateAsync(purchaseId, cancellationToken);
        var purchase = await repository.GetPurchaseForUpdateAsync(
            purchaseId,
            cancellationToken);
        if (purchase is null)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.NotFound);
        }

        if (purchase.Status != PurchaseStatuses.Draft)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.InvalidState);
        }

        if (HasActiveReceiving(purchase))
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.Conflict);
        }

        var supplier = await repository.GetSupplierByIdAsync(
            request.SupplierId,
            cancellationToken);
        if (supplier is null)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.NotFound);
        }

        if (!supplier.IsActive)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.InactiveSupplier);
        }

        var productsResult = await GetActiveProductsAsync(request.Lines, cancellationToken);
        if (productsResult.Error != PurchasingError.None)
        {
            return PurchasingResult<PurchaseResponse>.Failure(productsResult.Error);
        }

        await repository.RemoveRangeAsync(purchase.Lines.ToArray(), cancellationToken);
        purchase.SupplierId = supplier.SupplierId;
        purchase.SupplierNameSnapshot = supplier.Name;
        purchase.Lines = BuildLines(
            productsResult.Value!,
            request.Lines,
            purchase.PurchaseId,
            out var total);
        repository.AddRange(purchase.Lines);
        purchase.TotalAmount = total;
        purchase.Version = Guid.NewGuid();

        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PurchasingResult<PurchaseResponse>.Success(ToResponse(purchase));
    }

    public async Task<PurchasingResult<PurchaseResponse>> UpdatePurchaseStatusAsync(
        Guid purchaseId,
        string status,
        CancellationToken cancellationToken)
    {
        if (status != PurchaseStatuses.Cancelled)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.InvalidRequest);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await repository.LockPurchaseForUpdateAsync(purchaseId, cancellationToken);
        var purchase = await repository.GetPurchaseForUpdateAsync(
            purchaseId,
            cancellationToken);
        if (purchase is null)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.NotFound);
        }

        if (purchase.Status != PurchaseStatuses.Draft)
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.InvalidState);
        }

        if (HasActiveReceiving(purchase))
        {
            return PurchasingResult<PurchaseResponse>.Failure(PurchasingError.Conflict);
        }

        purchase.Status = PurchaseStatuses.Cancelled;
        purchase.Version = Guid.NewGuid();
        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PurchasingResult<PurchaseResponse>.Success(ToResponse(purchase));
    }

    private async Task<PurchasingResult<IReadOnlyList<Product>>> GetActiveProductsAsync(
        IReadOnlyList<PurchaseLineRequest> lines,
        CancellationToken cancellationToken)
    {
        var productIds = lines.Select(line => line.ProductId).Distinct().ToArray();
        var products = await repository.GetProductsByIdsAsync(productIds, cancellationToken);
        if (products.Count != productIds.Length)
        {
            return PurchasingResult<IReadOnlyList<Product>>.Failure(PurchasingError.NotFound);
        }

        if (products.Any(product => !product.IsActive))
        {
            return PurchasingResult<IReadOnlyList<Product>>.Failure(PurchasingError.InactiveProduct);
        }

        return PurchasingResult<IReadOnlyList<Product>>.Success(products);
    }

    private static PurchaseOrder CreatePurchaseEntity(
        Supplier supplier,
        IReadOnlyList<Product> products,
        IReadOnlyList<PurchaseLineRequest> requestedLines,
        Guid actorUserId,
        DateTime createdAt)
    {
        var purchase = new PurchaseOrder
        {
            PurchaseId = Guid.NewGuid(),
            SupplierId = supplier.SupplierId,
            SupplierNameSnapshot = supplier.Name,
            Status = PurchaseStatuses.Draft,
            CreatedBy = actorUserId,
            CreatedAt = createdAt
        };
        purchase.Lines = BuildLines(products, requestedLines, purchase.PurchaseId, out var total);
        purchase.TotalAmount = total;
        return purchase;
    }

    private static List<PurchaseOrderLine> BuildLines(
        IReadOnlyList<Product> products,
        IReadOnlyList<PurchaseLineRequest> requestedLines,
        Guid purchaseId,
        out decimal totalAmount)
    {
        var productsById = products.ToDictionary(product => product.ProductId);
        var lines = new List<PurchaseOrderLine>(requestedLines.Count);
        totalAmount = 0;
        foreach (var requestedLine in requestedLines)
        {
            var lineTotal = CalculateLineTotal(requestedLine);
            totalAmount += lineTotal;
            var product = productsById[requestedLine.ProductId];
            lines.Add(new PurchaseOrderLine
            {
                PurchaseLineId = Guid.NewGuid(),
                PurchaseId = purchaseId,
                ProductId = product.ProductId,
                ProductNameSnapshot = product.Name,
                SkuSnapshot = product.Sku,
                OrderedQuantity = requestedLine.OrderedQuantity,
                UnitCost = requestedLine.UnitCost,
                LineTotal = lineTotal
            });
        }

        return lines;
    }

    private static decimal CalculateLineTotal(PurchaseLineRequest line)
    {
        return decimal.Round(
            line.OrderedQuantity * line.UnitCost,
            2,
            MidpointRounding.AwayFromZero);
    }

    private static PurchasingError? ValidateLines(IReadOnlyList<PurchaseLineRequest>? lines)
    {
        if (lines is null || lines.Count == 0 || lines.Count > 200)
        {
            return PurchasingError.InvalidRequest;
        }

        var productIds = new HashSet<Guid>();
        decimal totalAmount = 0;
        foreach (var line in lines)
        {
            if (line is null
                || line.ProductId == Guid.Empty
                || !productIds.Add(line.ProductId)
                || line.OrderedQuantity <= 0
                || line.OrderedQuantity > MaximumQuantity
                || !HasScale(line.OrderedQuantity, 3)
                || line.UnitCost < 0
                || line.UnitCost > MaximumAmount
                || !HasScale(line.UnitCost, 2))
            {
                return PurchasingError.InvalidRequest;
            }

            if (line.UnitCost > 0 && line.OrderedQuantity > MaximumAmount / line.UnitCost)
            {
                return PurchasingError.InvalidRequest;
            }

            var lineTotal = decimal.Round(
                line.OrderedQuantity * line.UnitCost,
                2,
                MidpointRounding.AwayFromZero);
            if (lineTotal > MaximumAmount - totalAmount)
            {
                return PurchasingError.InvalidRequest;
            }

            totalAmount += lineTotal;
        }

        return null;
    }

    private static bool HasScale(decimal value, int scale)
    {
        return value == decimal.Round(value, scale, MidpointRounding.AwayFromZero);
    }

    private static PurchaseListItemResponse ToListItem(PurchaseOrder purchase)
    {
        return new PurchaseListItemResponse(
            purchase.PurchaseId,
            purchase.SupplierId,
            purchase.SupplierNameSnapshot,
            purchase.Status,
            purchase.TotalAmount,
            new DateTimeOffset(DateTime.SpecifyKind(purchase.CreatedAt, DateTimeKind.Utc)));
    }

    private static PurchaseResponse ToResponse(PurchaseOrder purchase)
    {
        return new PurchaseResponse(
            purchase.PurchaseId,
            purchase.SupplierId,
            purchase.SupplierNameSnapshot,
            purchase.Status,
            purchase.Lines
                .OrderBy(line => line.SkuSnapshot)
                .Select(line => new PurchaseLineResponse(
                    line.PurchaseLineId,
                    line.ProductId,
                    line.ProductNameSnapshot,
                    line.SkuSnapshot,
                    line.OrderedQuantity,
                    line.UnitCost,
                    line.LineTotal))
                .ToArray(),
            purchase.TotalAmount,
            purchase.Receivings
                .OrderByDescending(receiving => receiving.CreatedAt)
                .ThenByDescending(receiving => receiving.ReceivingId)
                .Select(receiving => (Guid?)receiving.ReceivingId)
                .FirstOrDefault(),
            new DateTimeOffset(DateTime.SpecifyKind(purchase.CreatedAt, DateTimeKind.Utc)),
            purchase.CreatedBy);
    }

    private static bool HasActiveReceiving(PurchaseOrder purchase)
    {
        return purchase.Receivings.Any(
            receiving => receiving.Status != ReceivingStatuses.Cancelled);
    }

    private static int GetSkip(int page, int pageSize) => (page - 1) * pageSize;

    private static PageResponse<T> CreatePage<T>(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalItems)
    {
        return new PageResponse<T>(
            items,
            page,
            pageSize,
            totalItems,
            totalItems == 0 ? 0 : (totalItems + pageSize - 1) / pageSize);
    }
}
