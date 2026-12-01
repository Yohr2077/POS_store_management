using Backend.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Backend.Tests.SqlServer;

/// <summary>
/// Opt-in access to a dedicated SQL Server test database.
///
/// Safety rules enforced here:
/// - Nothing runs unless <see cref="ConnectionStringVariable"/> is set.
/// - The database name must contain "Test" and must not be BaoMart or a system database.
/// - The database must already exist; these tests never create or drop databases.
/// - Pending migrations are applied only when <see cref="ApplyMigrationsVariable"/> is "1".
/// - MARS must be off, because EF Core does not create savepoints when MARS is enabled
///   and the lot creation race recovery relies on them.
/// Test data is created with unique names and is never deleted by the tests.
/// </summary>
internal static class SqlServerTestDatabase
{
    public const string ConnectionStringVariable = "BAOMART_SQLSERVER_TEST_CONNECTION";
    public const string ApplyMigrationsVariable = "BAOMART_SQLSERVER_TEST_APPLY_MIGRATIONS";

    private static readonly string[] ForbiddenDatabaseNames =
        ["BaoMart", "master", "model", "msdb", "tempdb"];

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static string? preparedConnectionString;

    public static bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionStringVariable));

    public static async Task<string> GetConnectionStringAsync()
    {
        await Gate.WaitAsync();
        try
        {
            if (preparedConnectionString is not null)
            {
                return preparedConnectionString;
            }

            var raw = Environment.GetEnvironmentVariable(ConnectionStringVariable);
            if (string.IsNullOrWhiteSpace(raw))
            {
                throw new InvalidOperationException(
                    $"{ConnectionStringVariable} is not set.");
            }

            var builder = new SqlConnectionStringBuilder(raw);
            Validate(builder);

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(builder.ConnectionString)
                .Options;
            await using var db = new AppDbContext(options);
            var creator = db.GetService<IRelationalDatabaseCreator>();
            if (!await creator.ExistsAsync())
            {
                throw new InvalidOperationException(
                    $"Database '{builder.InitialCatalog}' does not exist. These tests never "
                    + "create databases; ask the project owner to provide one.");
            }

            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            if (pending.Length > 0)
            {
                if (Environment.GetEnvironmentVariable(ApplyMigrationsVariable) != "1")
                {
                    throw new InvalidOperationException(
                        $"Database '{builder.InitialCatalog}' has {pending.Length} pending "
                        + $"migration(s): {string.Join(", ", pending)}. Set "
                        + $"{ApplyMigrationsVariable}=1 to apply them to this test database.");
                }

                await db.Database.MigrateAsync();
            }

            preparedConnectionString = builder.ConnectionString;
            return preparedConnectionString;
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>Rejects connection strings that could point at a non-test database.</summary>
    internal static void Validate(SqlConnectionStringBuilder builder)
    {
        var name = builder.InitialCatalog;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException(
                "The SQL Server test connection string must name a database (Initial Catalog).");
        }

        if (ForbiddenDatabaseNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing to run integration tests against database '{name}'.");
        }

        if (!name.Contains("Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Database '{name}' is not recognised as a test database; its name must contain 'Test'.");
        }

        if (builder.MultipleActiveResultSets)
        {
            throw new InvalidOperationException(
                "MultipleActiveResultSets must be disabled: EF Core does not create savepoints "
                + "with MARS, and the lot creation race recovery depends on them.");
        }
    }
}

/// <summary>A theory that is skipped unless a dedicated SQL Server test database is configured.</summary>
public sealed class SqlServerTheoryAttribute : TheoryAttribute
{
    public SqlServerTheoryAttribute()
    {
        if (!SqlServerTestDatabase.IsConfigured)
        {
            Skip = $"Set {SqlServerTestDatabase.ConnectionStringVariable} to a dedicated, "
                + "pre-created SQL Server test database to run this test.";
        }
    }
}

/// <summary>A fact that is skipped unless a dedicated SQL Server test database is configured.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (!SqlServerTestDatabase.IsConfigured)
        {
            Skip = $"Set {SqlServerTestDatabase.ConnectionStringVariable} to a dedicated, "
                + "pre-created SQL Server test database to run this test.";
        }
    }
}
