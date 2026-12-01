using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Repositories;

/// <summary>
/// Recognises a unique violation raised by the InventoryLot identity index
/// (ProductId, SupplierId, LotCode) and nothing else.
/// </summary>
public static class InventoryLotIdentityViolation
{
    public const string IndexName = "IX_InventoryLots_ProductId_SupplierId_LotCode";

    /// <summary>
    /// SQL Server reports a duplicate key on a unique index as error 2601 and on a
    /// UNIQUE constraint as 2627. Both messages quote the index/constraint name, so the
    /// name is matched to avoid treating other unique violations as a lot race.
    /// </summary>
    public static bool Matches(int sqlErrorNumber, string? message)
    {
        return sqlErrorNumber is 2601 or 2627
            && message is not null
            && message.Contains($"'{IndexName}'", StringComparison.Ordinal);
    }

    public static bool IsMatch(DbUpdateException exception)
    {
        return exception.GetBaseException() is Microsoft.Data.SqlClient.SqlException sqlException
            && sqlException.Errors
                .Cast<Microsoft.Data.SqlClient.SqlError>()
                .Any(error => Matches(error.Number, error.Message));
    }
}

/// <summary>
/// SQL Server child-table reads used inside Receiving/Purchase update transactions.
/// READCOMMITTEDLOCK makes each read take short-lived S locks (released after the row is
/// read) instead of Serializable key-range locks held until commit, while still waiting
/// for uncommitted writers (no dirty reads). This is safe only because every writer of
/// these rows first takes the UPDLOCK, HOLDLOCK lock on the parent purchase (and, for a
/// receiving's own rows, on the receiving), which the caller already holds.
/// </summary>
public static class ReceivingChildReadQueries
{
    public static IQueryable<PurchaseOrderLine> PurchaseLines(AppDbContext dbContext, Guid purchaseId) =>
        dbContext.PurchaseOrderDetails.FromSqlInterpolated(
            $"SELECT * FROM [PurchaseOrderDetails] WITH (READCOMMITTEDLOCK) WHERE [PurchaseId] = {purchaseId}");

    public static IQueryable<Receiving> PurchaseReceivings(AppDbContext dbContext, Guid purchaseId) =>
        dbContext.Receivings.FromSqlInterpolated(
            $"SELECT * FROM [Receivings] WITH (READCOMMITTEDLOCK) WHERE [PurchaseId] = {purchaseId}");

    public static IQueryable<ReceivingLine> ReceivingLines(AppDbContext dbContext, Guid receivingId) =>
        dbContext.ReceivingDetails.FromSqlInterpolated(
            $"SELECT * FROM [ReceivingDetails] WITH (READCOMMITTEDLOCK) WHERE [ReceivingId] = {receivingId}");

    public static IQueryable<int> HasMovements(AppDbContext dbContext, Guid receivingId) =>
        dbContext.Database.SqlQuery<int>(
            $"SELECT CASE WHEN EXISTS (SELECT 1 FROM [StockMovements] WITH (READCOMMITTEDLOCK) WHERE [ReceivingId] = {receivingId}) THEN 1 ELSE 0 END AS [Value]");
}

public class PurchasingRepository(AppDbContext dbContext) : IPurchasingRepository
{
    public virtual bool IsInventoryLotIdentityViolation(DbUpdateException exception) =>
        InventoryLotIdentityViolation.IsMatch(exception);

    public void Detach(InventoryLot lot) =>
        dbContext.Entry(lot).State = EntityState.Detached;

    public async Task<(IReadOnlyList<PurchaseOrder> Items, int TotalItems)> GetPurchasesPageAsync(
        int skip,
        int take,
        string? search,
        string? status,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PurchaseOrders.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(purchase =>
                purchase.SupplierNameSnapshot.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(purchase => purchase.Status == status);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(purchase => purchase.CreatedAt)
            .ThenBy(purchase => purchase.PurchaseId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    /// <summary>
    /// Loads a purchase with its lines and receivings for an update. Callers must already
    /// hold the U lock on the purchase row (<see cref="LockPurchaseForUpdateAsync"/>).
    /// On SQL Server the child rows are read with READCOMMITTEDLOCK: every writer of
    /// PurchaseOrderDetails and Receivings for a purchase takes that same U lock first,
    /// so the children cannot change while it is held and Serializable range locks on
    /// the child indexes are unnecessary (they caused the 1205 deadlocks in Task 2C-06E).
    /// </summary>
    public virtual async Task<PurchaseOrder?> GetPurchaseForUpdateAsync(
        Guid purchaseId,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return await GetPurchaseQuery(dbContext.PurchaseOrders)
                .SingleOrDefaultAsync(
                    purchase => purchase.PurchaseId == purchaseId,
                    cancellationToken);
        }

        var purchase = await dbContext.PurchaseOrders.SingleOrDefaultAsync(
            item => item.PurchaseId == purchaseId,
            cancellationToken);
        if (purchase is null)
        {
            return null;
        }

        await ReceivingChildReadQueries.PurchaseLines(dbContext, purchaseId)
            .LoadAsync(cancellationToken);
        await ReceivingChildReadQueries.PurchaseReceivings(dbContext, purchaseId)
            .LoadAsync(cancellationToken);
        return purchase;
    }

    public Task<PurchaseOrder?> GetPurchaseReadOnlyAsync(
        Guid purchaseId,
        CancellationToken cancellationToken)
    {
        return GetPurchaseQuery(dbContext.PurchaseOrders.AsNoTracking())
            .SingleOrDefaultAsync(
                purchase => purchase.PurchaseId == purchaseId,
                cancellationToken);
    }

    public async Task LockPurchaseForUpdateAsync(
        Guid purchaseId,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return;
        }

        await dbContext.PurchaseOrders
            .FromSqlInterpolated(
                $"SELECT * FROM [PurchaseOrders] WITH (UPDLOCK, HOLDLOCK) WHERE [PurchaseId] = {purchaseId}")
            .AsNoTracking()
            .Select(purchase => purchase.PurchaseId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<Supplier?> GetSupplierByIdAsync(
        Guid supplierId,
        CancellationToken cancellationToken)
    {
        return dbContext.Suppliers.AsNoTracking().SingleOrDefaultAsync(
            supplier => supplier.SupplierId == supplierId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetProductsByIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        return await dbContext.Products
            .AsNoTracking()
            .Where(product => productIds.Contains(product.ProductId))
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Receiving> Items, int TotalItems)> GetReceivingsPageAsync(
        int skip,
        int take,
        string? status,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Receivings.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(receiving => receiving.Status == status);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(receiving => receiving.PurchaseOrder)
            .OrderByDescending(receiving => receiving.CreatedAt)
            .ThenBy(receiving => receiving.ReceivingId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    /// <summary>
    /// Loads a receiving with its purchase, purchase lines, receiving lines and lots for an
    /// update. Callers must already hold the U locks on the purchase and the receiving.
    /// On SQL Server, PurchaseOrderDetails and ReceivingDetails are read with
    /// READCOMMITTEDLOCK (their writers take the purchase U lock first). Lots are read
    /// without a hint by primary key: they are insert-only and immutable after creation.
    /// </summary>
    public virtual async Task<Receiving?> GetReceivingForUpdateAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return await GetReceivingQuery(dbContext.Receivings)
                .SingleOrDefaultAsync(
                    receiving => receiving.ReceivingId == receivingId,
                    cancellationToken);
        }

        var receiving = await dbContext.Receivings.SingleOrDefaultAsync(
            item => item.ReceivingId == receivingId,
            cancellationToken);
        if (receiving is null)
        {
            return null;
        }

        await dbContext.PurchaseOrders
            .Where(purchase => purchase.PurchaseId == receiving.PurchaseId)
            .LoadAsync(cancellationToken);
        await ReceivingChildReadQueries.PurchaseLines(dbContext, receiving.PurchaseId)
            .LoadAsync(cancellationToken);
        await ReceivingChildReadQueries.ReceivingLines(dbContext, receivingId)
            .LoadAsync(cancellationToken);

        foreach (var lotId in receiving.Lines
            .Where(line => line.LotId is not null)
            .Select(line => line.LotId!.Value)
            .Distinct()
            .Order())
        {
            await dbContext.InventoryLots
                .Where(lot => lot.LotId == lotId)
                .LoadAsync(cancellationToken);
        }

        return receiving;
    }

    public Task<Receiving?> GetReceivingReadOnlyAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        return GetReceivingQuery(dbContext.Receivings.AsNoTracking())
            .SingleOrDefaultAsync(
                receiving => receiving.ReceivingId == receivingId,
                cancellationToken);
    }

    public virtual Task<InventoryLot?> GetInventoryLotForUpdateAsync(
        Guid productId,
        Guid supplierId,
        string lotCode,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return dbContext.InventoryLots.SingleOrDefaultAsync(
                lot => lot.ProductId == productId
                    && lot.SupplierId == supplierId
                    && lot.LotCode == lotCode,
                cancellationToken);
        }

        return dbContext.InventoryLots
            .FromSqlInterpolated(
                $"SELECT * FROM [InventoryLots] WITH (UPDLOCK, HOLDLOCK, INDEX([IX_InventoryLots_ProductId_SupplierId_LotCode])) WHERE [ProductId] = {productId} AND [SupplierId] = {supplierId} AND [LotCode] = {lotCode}")
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task LockReceivingForUpdateAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return;
        }

        await dbContext.Receivings
            .FromSqlInterpolated(
                $"SELECT * FROM [Receivings] WITH (UPDLOCK, HOLDLOCK) WHERE [ReceivingId] = {receivingId}")
            .AsNoTracking()
            .Select(receiving => receiving.ReceivingId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Duplicate-movement check for a receiving. Callers must hold the U locks on the
    /// purchase and the receiving; the only StockMovement writer (Confirm) takes them too,
    /// so on SQL Server the check is read with READCOMMITTEDLOCK instead of a Serializable
    /// range lock on IX_StockMovements_ReceivingId.
    /// </summary>
    public virtual async Task<bool> HasMovementsForReceivingAsync(
        Guid receivingId,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return await dbContext.StockMovements.AnyAsync(
                movement => movement.ReceivingId == receivingId,
                cancellationToken);
        }

        return await ReceivingChildReadQueries.HasMovements(dbContext, receivingId)
            .SingleAsync(cancellationToken) == 1;
    }

    public void Add(PurchaseOrder purchase) => dbContext.PurchaseOrders.Add(purchase);

    public void Add(Receiving receiving) => dbContext.Receivings.Add(receiving);

    public void Add(InventoryLot lot) => dbContext.InventoryLots.Add(lot);

    public void RemoveRange(IEnumerable<ReceivingLine> lines) =>
        dbContext.ReceivingDetails.RemoveRange(lines);

    public async Task RemoveRangeAsync(
        IReadOnlyCollection<PurchaseOrderLine> lines,
        CancellationToken cancellationToken)
    {
        if (lines.Count == 0)
        {
            return;
        }

        var lineIds = lines.Select(line => line.PurchaseLineId).ToArray();
        await dbContext.PurchaseOrderDetails
            .Where(line => lineIds.Contains(line.PurchaseLineId))
            .ExecuteDeleteAsync(cancellationToken);
        foreach (var line in lines)
        {
            dbContext.Entry(line).State = EntityState.Detached;
        }
    }

    public void AddRange(IEnumerable<PurchaseOrderLine> lines)
    {
        dbContext.PurchaseOrderDetails.AddRange(lines);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }

    private static IQueryable<PurchaseOrder> GetPurchaseQuery(
        IQueryable<PurchaseOrder> query)
    {
        return query
            .Include(purchase => purchase.Lines)
            .Include(purchase => purchase.Receivings)
            .AsSplitQuery();
    }

    private static IQueryable<Receiving> GetReceivingQuery(IQueryable<Receiving> query)
    {
        return query
            .Include(receiving => receiving.PurchaseOrder)
                .ThenInclude(purchase => purchase.Lines)
            .Include(receiving => receiving.Lines)
                .ThenInclude(line => line.PurchaseOrderLine)
            .Include(receiving => receiving.Lines)
                .ThenInclude(line => line.InventoryLot)
            .AsSplitQuery();
    }
}
