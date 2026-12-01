namespace Backend.Services;

/// <summary>On-hand stock of one lot, as input to FEFO allocation.</summary>
public sealed record FefoLotStock(
    Guid LotId,
    DateOnly? ExpiryDate,
    DateTime CreatedAt,
    decimal QuantityOnHand);

/// <summary>Quantity to take from one lot.</summary>
public sealed record FefoAllocation(Guid LotId, decimal Quantity);

/// <summary>
/// First-Expired-First-Out allocation. A lot is sellable on <c>today</c> (store date,
/// Asia/Ho_Chi_Minh) when it has stock and either ExpiryDate &gt;= today, or it has no
/// ExpiryDate and the product's Category does not require one. Sellable lots are used in
/// order ExpiryDate ASC (no ExpiryDate last), then CreatedAt ASC, then LotId.
/// </summary>
public static class FefoAllocator
{
    public static IReadOnlyList<FefoLotStock> GetSellableLotsInOrder(
        IEnumerable<FefoLotStock> lots,
        DateOnly today,
        bool categoryRequiresExpiryDate)
    {
        return lots
            .Where(lot => lot.QuantityOnHand > 0m
                && (lot.ExpiryDate is DateOnly expiryDate
                    ? expiryDate >= today
                    : !categoryRequiresExpiryDate))
            .OrderBy(lot => lot.ExpiryDate is null ? 1 : 0)
            .ThenBy(lot => lot.ExpiryDate)
            .ThenBy(lot => lot.CreatedAt)
            .ThenBy(lot => lot.LotId)
            .ToArray();
    }

    public static decimal GetAvailableQuantity(
        IEnumerable<FefoLotStock> lots,
        DateOnly today,
        bool categoryRequiresExpiryDate)
    {
        return GetSellableLotsInOrder(lots, today, categoryRequiresExpiryDate)
            .Sum(lot => lot.QuantityOnHand);
    }

    /// <summary>
    /// Allocates <paramref name="quantity"/> across sellable lots. Returns null when the
    /// sellable stock is insufficient; otherwise the allocations sum exactly to quantity
    /// and never exceed a lot's on-hand quantity.
    /// </summary>
    public static IReadOnlyList<FefoAllocation>? Allocate(
        IEnumerable<FefoLotStock> lots,
        decimal quantity,
        DateOnly today,
        bool categoryRequiresExpiryDate)
    {
        if (quantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity));
        }

        var allocations = new List<FefoAllocation>();
        var remaining = quantity;
        foreach (var lot in GetSellableLotsInOrder(lots, today, categoryRequiresExpiryDate))
        {
            var take = Math.Min(lot.QuantityOnHand, remaining);
            allocations.Add(new FefoAllocation(lot.LotId, take));
            remaining -= take;
            if (remaining == 0m)
            {
                return allocations;
            }
        }

        return null;
    }
}
