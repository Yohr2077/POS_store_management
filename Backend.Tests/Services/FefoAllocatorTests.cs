using System.Text.RegularExpressions;
using Backend.Services;

namespace Backend.Tests.Services;

public sealed class FefoAllocatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly DateTime BaseTime = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AllocatesEarliestExpiryFirstThenCreatedAtThenNoExpiryLast()
    {
        var noExpiry = Lot(null, 0, 10m);
        var later = Lot(Today.AddDays(30), 0, 10m);
        var soonNewer = Lot(Today.AddDays(5), 2, 1m);
        var soonOlder = Lot(Today.AddDays(5), 1, 1m);

        var allocations = FefoAllocator.Allocate(
            [noExpiry, later, soonNewer, soonOlder],
            15m,
            Today,
            categoryRequiresExpiryDate: false)!;

        Assert.Equal(
            new[]
            {
                (soonOlder.LotId, 1m),
                (soonNewer.LotId, 1m),
                (later.LotId, 10m),
                (noExpiry.LotId, 3m)
            },
            allocations.Select(item => (item.LotId, item.Quantity)).ToArray());
        Assert.Equal(15m, allocations.Sum(item => item.Quantity));
    }

    [Fact]
    public void ExpiredLotsAreNeverAllocatedButLotsExpiringTodayAre()
    {
        var expired = Lot(Today.AddDays(-1), 0, 100m);
        var expiresToday = Lot(Today, 1, 2m);

        var allocations = FefoAllocator.Allocate([expired, expiresToday], 2m, Today, false)!;

        var allocation = Assert.Single(allocations);
        Assert.Equal(expiresToday.LotId, allocation.LotId);
        Assert.Null(FefoAllocator.Allocate([expired, expiresToday], 2.001m, Today, false));
        Assert.Equal(2m, FefoAllocator.GetAvailableQuantity([expired, expiresToday], Today, false));
    }

    [Fact]
    public void LotsWithoutExpiryAreExcludedWhenTheCategoryRequiresExpiry()
    {
        var noExpiry = Lot(null, 0, 50m);
        var dated = Lot(Today.AddDays(10), 1, 1m);

        Assert.Null(FefoAllocator.Allocate([noExpiry, dated], 2m, Today, true));
        Assert.Equal(1m, FefoAllocator.GetAvailableQuantity([noExpiry, dated], Today, true));
        Assert.Equal(51m, FefoAllocator.GetAvailableQuantity([noExpiry, dated], Today, false));
    }

    [Fact]
    public void ReturnsNullWhenStockIsInsufficientAndIgnoresEmptyLots()
    {
        var empty = Lot(Today, 0, 0m);
        var some = Lot(Today.AddDays(1), 1, 1.5m);

        Assert.Null(FefoAllocator.Allocate([empty, some], 1.501m, Today, false));
        var allocation = Assert.Single(FefoAllocator.Allocate([empty, some], 1.5m, Today, false)!);
        Assert.Equal((some.LotId, 1.5m), (allocation.LotId, allocation.Quantity));
    }

    [Fact]
    public void OrderCodeIsBmPrefixedGuidWithinFortyCharacters()
    {
        var first = SalesService.CreateOrderCode();
        var second = SalesService.CreateOrderCode();

        Assert.Matches(new Regex("^BM-[0-9a-f]{32}$"), first);
        Assert.Equal(35, first.Length);
        Assert.True(first.Length <= 40);
        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData("1.555", "3.33", "5.18")]
    [InlineData("0.001", "0.01", "0.00")]
    [InlineData("0.5", "0.01", "0.01")]
    [InlineData("2", "10000", "20000")]
    public void LineTotalRoundsToTwoDecimalsAwayFromZero(string quantity, string price, string expected)
    {
        Assert.Equal(
            decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            SalesService.CalculateLineTotal(
                decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture),
                decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static FefoLotStock Lot(DateOnly? expiry, int createdOffsetMinutes, decimal quantity)
    {
        return new FefoLotStock(
            Guid.NewGuid(),
            expiry,
            BaseTime.AddMinutes(createdOffsetMinutes),
            quantity);
    }
}
