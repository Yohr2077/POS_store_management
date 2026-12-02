using Backend.Data;
using Backend.DemoSeed;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

// BaoMart demo data tool (docs/demo/DEMO_DATA.md).
// Configuration (environment variables only):
//   ConnectionStrings__DefaultConnection  application login (BaoMartApp) to the demo database; required.
//   BAOMART_DEMO_ADMIN_CONNECTION         optional administrator login to the same demo server. When set,
//                                         the tool first creates the database, applies the migrations and
//                                         creates the application login (Docker demo stack only).
// The database name must start with "BaoMartDemo"; the tool never writes to any other database.
// When demo data is already present it only runs the checks again (safe to rerun).
// Exit codes: 0 created (or already present) and verified, 1 a step or a check failed, 2 refused.

if (args.Length != 0)
{
    Console.Error.WriteLine("This command accepts no arguments. Set ConnectionStrings__DefaultConnection.");
    return 2;
}

var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
var connectionString = configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("ConnectionStrings__DefaultConnection is not set.");
    return 2;
}

SqlConnectionStringBuilder target;
try
{
    target = new SqlConnectionStringBuilder(connectionString);
}
catch (ArgumentException)
{
    Console.Error.WriteLine("ConnectionStrings__DefaultConnection is not a valid SQL Server connection string.");
    return 2;
}

Console.WriteLine($"Server:   {target.DataSource}");
Console.WriteLine($"Database: {target.InitialCatalog}");
Console.WriteLine($"Login:    {(target.IntegratedSecurity ? "(integrated)" : target.UserID)}");
if (!DemoSeedGuard.IsDemoDatabaseName(target.InitialCatalog))
{
    Console.Error.WriteLine($"REFUSED: database name must start with '{DemoSeedGuard.DatabaseNamePrefix}'. Nothing was written.");
    return 2;
}

var services = new ServiceCollection()
    .AddDemoSeed(options => options.UseSqlServer(connectionString))
    .BuildServiceProvider();

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

try
{
    var adminConnectionString = configuration["BAOMART_DEMO_ADMIN_CONNECTION"];
    if (!string.IsNullOrWhiteSpace(adminConnectionString))
    {
        await DemoDatabasePreparer.PrepareAsync(adminConnectionString, target, Console.WriteLine, cancellation.Token);
    }

    DateOnly? existingDemoDay = null;
    await using (var scope = services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var actualName = await db.Database
            .SqlQueryRaw<string>("SELECT DB_NAME() AS [Value]")
            .SingleAsync(cancellation.Token);
        if (!string.Equals(actualName, target.InitialCatalog, StringComparison.Ordinal)
            || !DemoSeedGuard.IsDemoDatabaseName(actualName))
        {
            Console.Error.WriteLine($"REFUSED: connected database is '{actualName}'. Nothing was written.");
            return 2;
        }

        var pending = (await db.Database.GetPendingMigrationsAsync(cancellation.Token)).ToArray();
        var applied = (await db.Database.GetAppliedMigrationsAsync(cancellation.Token)).ToArray();
        if (applied.Length == 0 || pending.Length != 0)
        {
            Console.Error.WriteLine($"REFUSED: schema is not up to date ({applied.Length} applied, {pending.Length} pending migrations). Apply all migrations first. Nothing was written.");
            return 2;
        }

        Console.WriteLine($"Schema:   {applied.Length} migrations, latest {applied[^1]}");

        if (await db.Users.AnyAsync(cancellation.Token))
        {
            // Demo data from an earlier run: its day D is the day after the last sale.
            var lastSale = await db.SalesOrders.AsNoTracking()
                .OrderByDescending(order => order.CreatedAt)
                .Select(order => (DateTime?)order.CreatedAt)
                .FirstOrDefaultAsync(cancellation.Token);
            existingDemoDay = lastSale is DateTime last
                ? DemoTimeline.StoreDateOfUtc(last).AddDays(1)
                : DemoTimeline.CurrentStoreDate(TimeProvider.System);
        }
    }

    var today = existingDemoDay ?? DemoTimeline.CurrentStoreDate(TimeProvider.System);
    DemoSeedResult? result = null;
    if (existingDemoDay is null)
    {
        var seeder = services.GetRequiredService<DemoDataSeeder>();
        result = await seeder.SeedAsync(target.InitialCatalog, today, Console.WriteLine, cancellation.Token);
        if (result.Status != DemoSeedStatus.Seeded)
        {
            Console.Error.WriteLine($"REFUSED: {result.Message}");
            return 2;
        }
    }
    else
    {
        Console.WriteLine($"Demo data already present (created on D = {today:yyyy-MM-dd}); nothing written, checking it again.");
    }

    IReadOnlyList<DemoCheck> checks;
    await using (var scope = services.CreateAsyncScope())
    {
        checks = await DemoDataVerifier.VerifyAsync(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            today,
            cancellation.Token);
    }

    foreach (var check in checks)
    {
        Console.WriteLine($"{(check.Passed ? "PASS" : "FAIL")} {check.Code} {check.Name}: {check.Detail}");
    }

    if (result?.Summary is { } summary)
    {
        foreach (var (seller, orders) in summary.OrdersBySeller)
        {
            Console.WriteLine($"Orders by {seller}: {orders}");
        }
    }

    if (checks.Any(check => !check.Passed))
    {
        Console.Error.WriteLine("Demo data was created but at least one check FAILED. Recreate the demo database before using it.");
        return 1;
    }

    Console.WriteLine($"Done. Sign in with any demo account, password {DemoCatalog.DemoPassword}");
    return 0;
}
catch (DemoSeedException exception)
{
    Console.Error.WriteLine($"FAILED: {exception.Message} The demo database is incomplete; drop and recreate it.");
    return 1;
}
catch (SqlException exception)
{
    Console.Error.WriteLine($"FAILED: SQL Server error {exception.Number}: {exception.Message}");
    return 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled. The demo database may be incomplete; drop and recreate it.");
    return 1;
}
