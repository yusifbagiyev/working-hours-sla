namespace WorkingHours.Tests;

/// <summary>
/// Dates for the tests, all in the first week of March 2027 in Baku time:
/// the 1st is a Monday, the 5th a Friday, the 6th a Saturday, the 7th a Sunday.
/// </summary>
internal static class Baku
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Baku");

    public static DateTime Utc(int day, int hour, int minute = 0) =>
        TimeZoneInfo.ConvertTimeToUtc(new DateTime(2027, 3, day, hour, minute, 0), Zone);

    public static DateOnly Day(int day) => new(2027, 3, day);
}
