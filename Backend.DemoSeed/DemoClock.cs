namespace Backend.DemoSeed;

/// <summary>
/// Settable clock injected as the application's <see cref="TimeProvider"/>, so the real
/// purchasing, receiving and sales services record past timestamps for the demo data.
/// </summary>
public sealed class DemoClock : TimeProvider
{
    private DateTimeOffset utcNow = DateTimeOffset.UnixEpoch;

    public override DateTimeOffset GetUtcNow() => utcNow;

    public void Set(DateTimeOffset value) => utcNow = value.ToUniversalTime();
}

/// <summary>
/// Store calendar of the demo data. Day offsets are relative to <see cref="Today"/> (D),
/// the store date (Asia/Ho_Chi_Minh) on which the tool runs.
/// </summary>
public sealed class DemoTimeline(DateOnly today)
{
    public static readonly TimeZoneInfo StoreTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public DateOnly Today { get; } = today;

    public DateOnly Day(int offset) => Today.AddDays(offset);

    /// <summary>UTC instant of store-local time <paramref name="hour"/>:<paramref name="minute"/>:<paramref name="second"/> on D + offset.</summary>
    public DateTimeOffset At(int dayOffset, int hour, int minute, int second = 0)
    {
        var local = Day(dayOffset).ToDateTime(new TimeOnly(hour, minute, second), DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, StoreTimeZone), TimeSpan.Zero);
    }

    public static DateOnly StoreDateOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, StoreTimeZone).DateTime);

    /// <summary>Store date of a UTC value read from the database (Kind may be Unspecified).</summary>
    public static DateOnly StoreDateOfUtc(DateTime utc) =>
        StoreDateOf(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)));

    public static DateOnly CurrentStoreDate(TimeProvider clock) => StoreDateOf(clock.GetUtcNow());
}
