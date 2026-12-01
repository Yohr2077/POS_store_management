using Backend.Models;

namespace Backend.Repositories;

/// <summary>
/// The signed-in account as seen by Sales: its Employee, role and active flags. Read from
/// the database on every request; the JWT carries only the UserId.
/// </summary>
public sealed record SalesActor(
    Guid UserId,
    Guid EmployeeId,
    string? EmployeeName,
    string RoleCode,
    bool UserIsActive,
    bool EmployeeIsActive);

/// <summary>An active product with its Category and its lot inventory rows (with lots).</summary>
public sealed record PosProductStock(Product Product, IReadOnlyList<Inventory> LotRows);

public interface ISalesRepository
{
    Task<SalesActor?> GetActorAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Products with their Category, not tracked.</summary>
    Task<IReadOnlyList<Product>> GetProductsWithCategoryAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    /// <summary>Inventory lots by id, not tracked (lots are immutable after creation).</summary>
    Task<IReadOnlyDictionary<Guid, InventoryLot>> GetLotsByIdsAsync(
        IReadOnlyCollection<Guid> lotIds,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<PosProductStock> Items, int TotalItems)> GetPosProductsPageAsync(
        int skip,
        int take,
        string? search,
        string? barcode,
        CancellationToken cancellationToken);

    /// <summary>Orders with their Payment, newest first. employeeId null means all orders.</summary>
    Task<(IReadOnlyList<SalesOrder> Items, int TotalItems)> GetSalesOrdersPageAsync(
        int skip,
        int take,
        Guid? employeeId,
        CancellationToken cancellationToken);

    /// <summary>An order with lines, lot allocations (with lots) and payment, not tracked.</summary>
    Task<SalesOrder?> GetSalesOrderAsync(Guid salesOrderId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string?>> GetEmployeeNamesAsync(
        IReadOnlyCollection<Guid> employeeIds,
        CancellationToken cancellationToken);

    void Add(SalesOrder order);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
