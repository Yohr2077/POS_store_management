using Backend.Authorization;
using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.DemoSeed;

/// <summary>Preconditions checked before anything is written (docs/demo/DEMO_DATA.md, section 2).</summary>
public static class DemoSeedGuard
{
    /// <summary>Demo databases are named BaoMartDemo, BaoMartDemo_2, ... (ordinal, case-sensitive).</summary>
    public const string DatabaseNamePrefix = "BaoMartDemo";

    public static readonly IReadOnlyList<string> RequiredRoleCodes =
    [
        RoleAuthorizationPolicies.AdminRole,
        RoleAuthorizationPolicies.ManagerRole,
        RoleAuthorizationPolicies.CashierRole,
        RoleAuthorizationPolicies.WarehouseStaffRole
    ];

    public static bool IsDemoDatabaseName(string? databaseName) =>
        databaseName is not null
        && databaseName.StartsWith(DatabaseNamePrefix, StringComparison.Ordinal);

    /// <summary>Returns null when the database holds no accounts and no business data and has the four system roles.</summary>
    public static async Task<string?> FindStateProblemAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().ToListAsync(cancellationToken);
        foreach (var code in RequiredRoleCodes)
        {
            var role = roles.SingleOrDefault(item => string.Equals(item.RoleCode, code, StringComparison.Ordinal));
            if (role is null || !role.IsActive || !role.IsSystemRole)
            {
                return $"Role {code} is missing, inactive or not a system role (apply the migrations first).";
            }
        }

        var tables = new (string Name, Func<Task<bool>> HasRows)[]
        {
            ("Users", () => db.Users.AnyAsync(cancellationToken)),
            ("Employees", () => db.Employees.AnyAsync(cancellationToken)),
            ("Categories", () => db.Categories.AnyAsync(cancellationToken)),
            ("Suppliers", () => db.Suppliers.AnyAsync(cancellationToken)),
            ("Products", () => db.Products.AnyAsync(cancellationToken)),
            ("PurchaseOrders", () => db.PurchaseOrders.AnyAsync(cancellationToken)),
            ("PurchaseOrderDetails", () => db.PurchaseOrderDetails.AnyAsync(cancellationToken)),
            ("Receivings", () => db.Receivings.AnyAsync(cancellationToken)),
            ("ReceivingDetails", () => db.ReceivingDetails.AnyAsync(cancellationToken)),
            ("InventoryLots", () => db.InventoryLots.AnyAsync(cancellationToken)),
            ("Inventory", () => db.Inventory.AnyAsync(cancellationToken)),
            ("StockMovements", () => db.StockMovements.AnyAsync(cancellationToken)),
            ("SalesOrders", () => db.SalesOrders.AnyAsync(cancellationToken)),
            ("SalesOrderLines", () => db.SalesOrderLines.AnyAsync(cancellationToken)),
            ("SalesOrderLineLots", () => db.SalesOrderLineLots.AnyAsync(cancellationToken)),
            ("Payments", () => db.Payments.AnyAsync(cancellationToken))
        };

        foreach (var (name, hasRows) in tables)
        {
            if (await hasRows())
            {
                return $"Table {name} is not empty. The demo data is created only once; drop and recreate the demo database to start again.";
            }
        }

        return null;
    }
}
