using Backend.Data;
using Backend.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Data;

/// <summary>
/// Task 2C-06E: SQL text of the SQL Server child-table reads. Uses the SQL Server
/// provider only to translate queries (ToQueryString); no connection is opened. This does
/// not prove the locks SQL Server takes, only that the intended hint and predicate are sent.
/// </summary>
public sealed class ReceivingChildReadQueriesTests
{
    public static TheoryData<string, string, string> Queries => new()
    {
        { "PurchaseLines", "[PurchaseOrderDetails] WITH (READCOMMITTEDLOCK)", "[PurchaseId] = @" },
        { "PurchaseReceivings", "[Receivings] WITH (READCOMMITTEDLOCK)", "[PurchaseId] = @" },
        { "ReceivingLines", "[ReceivingDetails] WITH (READCOMMITTEDLOCK)", "[ReceivingId] = @" },
        { "HasMovements", "[StockMovements] WITH (READCOMMITTEDLOCK)", "[ReceivingId] = @" }
    };

    [Theory]
    [MemberData(nameof(Queries))]
    public void ChildReadUsesReadCommittedLockAndAParameterizedParentKey(
        string query,
        string expectedTableAndHint,
        string expectedPredicate)
    {
        using var context = CreateContext();
        var id = Guid.NewGuid();
        var sql = query switch
        {
            "PurchaseLines" => ReceivingChildReadQueries.PurchaseLines(context, id).ToQueryString(),
            "PurchaseReceivings" => ReceivingChildReadQueries.PurchaseReceivings(context, id).ToQueryString(),
            "ReceivingLines" => ReceivingChildReadQueries.ReceivingLines(context, id).ToQueryString(),
            _ => ReceivingChildReadQueries.HasMovements(context, id).ToQueryString()
        };

        Assert.Contains(expectedTableAndHint, sql);
        Assert.Contains(expectedPredicate, sql);
        Assert.DoesNotContain("SERIALIZABLE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("HOLDLOCK", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NOLOCK", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(id.ToString(), sql.Split('\n').Skip(1).Aggregate(string.Empty, string.Concat));
    }

    [Fact]
    public void HintsAreNotUsedForInventoryLotsOrCategories()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepositoryRoot(), "Backend", "Repositories", "PurchasingRepository.cs"));
        var hinted = source.Split('\n').Where(line => line.Contains("READCOMMITTEDLOCK)")).ToArray();

        Assert.Equal(4, hinted.Length);
        Assert.DoesNotContain(hinted, line => line.Contains("[InventoryLots]")
            || line.Contains("[Inventory]")
            || line.Contains("[Categories]")
            || line.Contains("[Products]"));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Backend", "Repositories")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                "Server=localhost;Database=BaoMartModelTests;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new AppDbContext(options);
    }
}
