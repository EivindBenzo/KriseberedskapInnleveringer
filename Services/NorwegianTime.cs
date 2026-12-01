namespace HeimevernetInnlevering1.Services;

/// <summary>
/// Converts times typed by users (browser datetime-local fields, which have no time zone) to UTC.
/// The users are in Norway, so the server's own time zone (often UTC in Docker) must not decide the result.
/// </summary>
public static class NorwegianTime
{
    private static readonly TimeZoneInfo Zone = FindZone();

    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => TimeZoneInfo.ConvertTimeToUtc(value, Zone)
    };

    private static TimeZoneInfo FindZone()
    {
        foreach (var id in new[] { "Europe/Oslo", "W. Europe Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.Local;
    }
}
