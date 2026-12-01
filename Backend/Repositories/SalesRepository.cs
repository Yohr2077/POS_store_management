using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Repositories;

public sealed class SalesRepository(AppDbContext dbContext) : ISalesRepository
{
    public Task<SalesActor?> GetActorAsync(Guid userId, CancellationToken cancellationToken)
    {
        return dbContext.Users
            .AsNoTracking()
            .Where(user => user.UserId == userId)
            .Select(user => new SalesActor(
                user.UserId,
                user.EmployeeId,
                user.Employee.FullName,
                user.Role.RoleCode,
                user.IsActive,
                user.Employee.IsActive))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetProductsWithCategoryAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return [];
        }

        // Not tracked: a tracked Product reused from an earlier read in this context could
        // hide a price, status or Category changed by another request.
        return await dbContext.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .Where(product => productIds.Contains(product.ProductId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, InventoryLot>> GetLotsByIdsAsync(
        IReadOnlyCollection<Guid> lotIds,
        CancellationToken cancellationToken)
    {
        if (lotIds.Count == 0)
        {
            return new Dictionary<Guid, InventoryLot>();
        }

        return await dbContext.InventoryLots
            .AsNoTracking()
            .Where(lot => lotIds.Contains(lot.LotId))
            .ToDictionaryAsync(lot => lot.LotId, cancellationToken);
    }

    public async Task<(IReadOnlyList<PosProductStock> Items, int TotalItems)> GetPosProductsPageAsync(
        int skip,
        int take,
        string? search,
        string? barcode,
        CancellationToken cancellationToken)
    {
        var products = dbContext.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .Where(product => product.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            products = products.Where(product =>
                product.Name.Contains(search)
                || product.Sku.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(barcode))
        {
            products = products.Where(product => product.Barcode == barcode);
        }

        var totalItems = await products.CountAsync(cancellationToken);
        var page = await products
            .OrderBy(product => product.Sku)
            .ThenBy(product => product.ProductId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        var productIds = page.Select(product => product.ProductId).ToArray();
        var rows = productIds.Length == 0
            ? []
            : await dbContext.Inventory
                .AsNoTracking()
                .Include(inventory => inventory.InventoryLot)
                .Where(inventory => productIds.Contains(inventory.ProductId)
                    && inventory.LotId != null)
                .ToListAsync(cancellationToken);
        var rowsByProduct = rows.ToLookup(inventory => inventory.ProductId);
        return (
            page.Select(product => new PosProductStock(
                product,
                rowsByProduct[product.ProductId].ToArray())).ToArray(),
            totalItems);
    }

    public async Task<(IReadOnlyList<SalesOrder> Items, int TotalItems)> GetSalesOrdersPageAsync(
        int skip,
        int take,
        Guid? employeeId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.SalesOrders
            .AsNoTracking()
            .Include(order => order.Payment)
            .AsQueryable();
        if (employeeId.HasValue)
        {
            query = query.Where(order => order.EmployeeId == employeeId.Value);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(order => order.CreatedAt)
            .ThenBy(order => order.SalesOrderId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public Task<SalesOrder?> GetSalesOrderAsync(
        Guid salesOrderId,
        CancellationToken cancellationToken)
    {
        return dbContext.SalesOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(order => order.Lines)
                .ThenInclude(line => line.LotAllocations)
                    .ThenInclude(allocation => allocation.InventoryLot)
            .Include(order => order.Payment)
            .SingleOrDefaultAsync(
                order => order.SalesOrderId == salesOrderId,
                cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string?>> GetEmployeeNamesAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken)
    {
        if (employeeIds.Count == 0)
        {
            return new Dictionary<Guid, string?>();
        }

        return await dbContext.Employees
            .AsNoTracking()
            .Where(employee => employeeIds.Contains(employee.EmployeeId))
            .ToDictionaryAsync(
                employee => employee.EmployeeId,
                employee => employee.FullName,
                cancellationToken);
    }

    public void Add(SalesOrder order) => dbContext.SalesOrders.Add(order);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
