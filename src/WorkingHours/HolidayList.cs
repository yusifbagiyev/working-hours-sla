using System.Globalization;

namespace WorkingHours;

/// <summary>
/// Holidays as an administrator types them: "08.03.2027", one date a line or separated by commas,
/// and a run of days as "20.03.2027 - 24.03.2027". A run is at most 31 days.
/// </summary>
public static class HolidayList
{
    private static readonly string[] Formats = ["dd.MM.yyyy", "d.M.yyyy"];

    private const int MaxRun = 31;

    // Null when some line is neither a date nor a run
    public static List<DateOnly>? Parse(string? text)
    {
        var days = new List<DateOnly>();
        foreach (var part in (text ?? string.Empty).Split(['\n', '\r', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var ends = part.Split(['-', '–', '—'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (ends.Length is 0 or > 2 || !TryDate(ends[0], out var first))
            {
                return null;
            }

            var last = first;
            if (ends.Length == 2 && (!TryDate(ends[1], out last) || last < first || last.DayNumber - first.DayNumber >= MaxRun))
            {
                return null;
            }

            // Counted by day numbers: a run that ends on 31.12.9999 has no next day to step to
            for (var number = first.DayNumber; number <= last.DayNumber; number++)
            {
                days.Add(DateOnly.FromDayNumber(number));
            }
        }

        return [.. days.Distinct().Order()];
    }

    // Days in a row become one line, at most 31 days each, so that Parse accepts the text again
    public static string Format(IEnumerable<DateOnly> days)
    {
        var lines = new List<string>();
        DateOnly? start = null, end = null;
        foreach (var day in days.Order())
        {
            if (start is { } s && end is { } e && day.DayNumber == e.DayNumber + 1 && day.DayNumber - s.DayNumber < MaxRun)
            {
                end = day;
                continue;
            }

            Flush();
            start = end = day;
        }

        Flush();
        return string.Join("\n", lines);

        void Flush()
        {
            if (start is not { } s || end is not { } e)
            {
                return;
            }

            lines.Add(s == e ? Show(s) : $"{Show(s)} - {Show(e)}");
        }
    }

    private static string Show(DateOnly day) => day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private static bool TryDate(string text, out DateOnly day) =>
        DateOnly.TryParseExact(text, Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
}
