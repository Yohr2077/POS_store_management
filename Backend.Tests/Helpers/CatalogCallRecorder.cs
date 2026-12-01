using Backend.Data;
using Backend.Models;
using Backend.Repositories;

namespace Backend.Tests.Helpers;

/// <summary>
/// Records Catalog repository calls and whether each ran inside a transaction. This
/// verifies call order only; it does not observe SQL Server locks.
/// </summary>
internal sealed class CatalogCallRecorder
{
    private readonly object gate = new();
    private readonly List<(string Call, bool InTransaction, Guid[] Ids)> calls = [];

    /// <summary>Runs once, right after the first Product -> Category read outside a transaction.</summary>
    public Func<Task>? AfterFirstPreRead { get; set; }

    public void Reset()
    {
        lock (gate)
        {
            calls.Clear();
            AfterFirstPreRead = null;
        }
    }

    public void Record(string call, bool inTransaction, IEnumerable<Guid> ids)
    {
        lock (gate)
        {
            calls.Add((call, inTransaction, ids.ToArray()));
        }
    }

    public (string Call, bool InTransaction, Guid[] Ids)[] Snapshot()
    {
        lock (gate)
        {
            return calls.ToArray();
        }
    }

    /// <summary>Category ids actually locked, in lock order.</summary>
    public Guid[] LockedCategoryIds() => Snapshot()
        .Where(call => call.Call == "LockCategory")
        .SelectMany(call => call.Ids)
        .ToArray();

    /// <summary>Receiving create/update/confirm protocol.</summary>
    public void AssertCategoryFirstProtocol(IReadOnlyCollection<Guid> expectedCategoryIds)
    {
        var snapshot = Snapshot();

        // 1. The first Product -> Category read happens before the transaction.
        Assert.Equal("GetProductCategoryIds", snapshot[0].Call);
        Assert.False(snapshot[0].InTransaction);

        // 2. Categories are locked inside the transaction, ascending, before any
        //    in-transaction Product read.
        var lockIndex = Array.FindIndex(snapshot, call => call.Call == "LockCategories");
        Assert.True(lockIndex > 0);
        Assert.True(snapshot[lockIndex].InTransaction);
        Assert.Equal(
            expectedCategoryIds.Distinct().Order().ToArray(),
            snapshot[lockIndex].Ids);
        Assert.DoesNotContain(
            snapshot.Take(lockIndex),
            call => call.Call == "GetProductCategoryIds" && call.InTransaction);

        // 3. The mapping is read again under the lock.
        Assert.Contains(
            snapshot.Skip(lockIndex + 1),
            call => call.Call == "GetProductCategoryIds" && call.InTransaction);
    }

    /// <summary>Child-table reads recorded by the purchasing repository.</summary>
    public static readonly string[] ChildReads =
        ["GetPurchaseForUpdate", "GetReceivingForUpdate", "HasMovementsForReceiving"];

    /// <summary>
    /// Task 2C-06E: inside the transaction the Category lock comes before every
    /// child-table read, so no child range lock is held while waiting for a Category.
    /// </summary>
    public void AssertCategoryLockBeforeChildReads()
    {
        var snapshot = Snapshot();
        var lockIndex = Array.FindIndex(snapshot, call => call.Call == "LockCategories");
        var firstChildRead = Array.FindIndex(snapshot, call => ChildReads.Contains(call.Call));
        Assert.True(lockIndex >= 0, "No Category lock was recorded.");
        Assert.True(firstChildRead >= 0, "No child-table read was recorded.");
        Assert.True(
            lockIndex < firstChildRead,
            $"Category lock at {lockIndex} came after child read '{snapshot[firstChildRead].Call}' at {firstChildRead}.");
        Assert.All(
            snapshot.Where(call => ChildReads.Contains(call.Call)),
            call => Assert.True(call.InTransaction));
        Assert.Single(snapshot, call => call.Call == "LockCategories");
    }
    /// <summary>ProductService.UpdateAsync protocol.</summary>
    public void AssertProductUpdateProtocol(IReadOnlyCollection<Guid> expectedCategoryIds)
    {
        var snapshot = Snapshot();

        // 1. The current CategoryId is read before the transaction, without the entity.
        Assert.Equal("GetProductCategoryIds", snapshot[0].Call);
        Assert.False(snapshot[0].InTransaction);

        // 2. Each distinct Category is locked exactly once, ascending, in the transaction.
        var expected = expectedCategoryIds.Distinct().Order().ToArray();
        Assert.Equal(expected, LockedCategoryIds());
        Assert.All(
            snapshot.Where(call => call.Call == "LockCategory"),
            call => Assert.True(call.InTransaction));

        // 3. The Product is read only after every Category lock.
        var lastLock = Array.FindLastIndex(snapshot, call => call.Call == "LockCategory");
        var firstProductRead = FirstIndex(snapshot, "GetProductById");
        Assert.True(firstProductRead > lastLock);
        Assert.True(snapshot[firstProductRead].InTransaction);
    }

    private static int FirstIndex((string Call, bool InTransaction, Guid[] Ids)[] snapshot, string call) =>
        Array.FindIndex(snapshot, item => item.Call == call);
}

/// <summary>CatalogRepository that reports its calls to <see cref="CatalogCallRecorder"/>.</summary>
internal sealed class RecordingCatalogRepository : CatalogRepository
{
    private readonly AppDbContext db;
    private readonly CatalogCallRecorder recorder;

    public RecordingCatalogRepository(AppDbContext db, CatalogCallRecorder recorder)
        : base(db)
    {
        this.db = db;
        this.recorder = recorder;
    }

    private bool InTransaction => db.Database.CurrentTransaction is not null;

    public override async Task<IReadOnlyDictionary<Guid, Guid>> GetProductCategoryIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var inTransaction = InTransaction;
        recorder.Record("GetProductCategoryIds", inTransaction, productIds);
        var result = await base.GetProductCategoryIdsAsync(productIds, cancellationToken);
        if (!inTransaction && recorder.AfterFirstPreRead is { } hook)
        {
            recorder.AfterFirstPreRead = null;
            await hook();
        }

        return result;
    }

    public override Task LockCategoriesForExpiryPolicyAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken cancellationToken)
    {
        recorder.Record("LockCategories", InTransaction, categoryIds);
        return base.LockCategoriesForExpiryPolicyAsync(categoryIds, cancellationToken);
    }

    public override Task LockCategoryForExpiryPolicyAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        recorder.Record("LockCategory", InTransaction, [categoryId]);
        return base.LockCategoryForExpiryPolicyAsync(categoryId, cancellationToken);
    }

    public override Task<Product?> GetProductByIdAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        recorder.Record("GetProductById", InTransaction, [productId]);
        return base.GetProductByIdAsync(productId, cancellationToken);
    }
}
