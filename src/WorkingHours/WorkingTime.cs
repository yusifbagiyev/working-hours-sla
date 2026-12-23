namespace WorkingHours;

/// <summary>
/// The working time one ticket's deadline is counted in: the hours of the people on it, joined together.
/// A Saturday or a holiday counts only when one of them works that day. Sundays never count.
/// </summary>
public sealed class WorkingTime
{
    // How far ahead a due time is looked for, so that a calendar with no working hours cannot loop forever
    private const int MaxDays = 400;

    private readonly WorkCalendar _calendar;
    private readonly IReadOnlyList<(Guid Id, TimeOnly From, TimeOnly To)> _people;
    private readonly TimeZoneInfo _zone;
    private readonly Func<Guid, DateOnly, bool>? _isAway;

    // people: null hours mean the team's hours. isAway: a person on leave or sick that day adds no hours
    public WorkingTime(WorkCalendar calendar, IEnumerable<(Guid Id, TimeOnly? From, TimeOnly? To)> people, TimeZoneInfo zone, Func<Guid, DateOnly, bool>? isAway = null)
    {
        _calendar = calendar;
        _zone = zone;
        _isAway = isAway;
        _people = [.. people.Select(p => (p.Id, p.From ?? calendar.WeekdayFrom, p.To ?? calendar.WeekdayTo))];
    }

    /// <summary>The moment that is the given number of working minutes after fromUtc.</summary>
    public DateTime After(DateTime fromUtc, double minutes)
    {
        var local = ToLocal(fromUtc);
        var left = TimeSpan.FromMinutes(Math.Max(0, minutes));
        var day = DateOnly.FromDateTime(local);
        for (var i = 0; i < MaxDays; i++, day = day.AddDays(1))
        {
            foreach (var (from, to) in Windows(day))
            {
                var start = day.ToDateTime(from);
                var end = day.ToDateTime(to);
                if (end <= local)
                {
                    continue;
                }

                if (start < local)
                {
                    start = local;
                }

                if (end - start >= left)
                {
                    return ToUtc(start + left);
                }

                left -= end - start;
            }
        }

        // Nobody works in the days looked at. The ticket still needs a due time, so the minutes are counted by the clock
        return fromUtc.AddMinutes(Math.Max(0, minutes));
    }

    public double MinutesBetween(DateTime fromUtc, DateTime toUtc)
    {
        if (toUtc <= fromUtc)
        {
            return 0;
        }

        var from = ToLocal(fromUtc);
        var to = ToLocal(toUtc);
        var last = DateOnly.FromDateTime(to);
        var total = TimeSpan.Zero;
        for (var day = DateOnly.FromDateTime(from); day <= last; day = day.AddDays(1))
        {
            foreach (var (windowFrom, windowTo) in Windows(day))
            {
                var start = day.ToDateTime(windowFrom);
                var end = day.ToDateTime(windowTo);
                if (start < from)
                {
                    start = from;
                }

                if (end > to)
                {
                    end = to;
                }

                if (end > start)
                {
                    total += end - start;
                }
            }
        }

        return total.TotalMinutes;
    }

    private List<(TimeOnly From, TimeOnly To)> Windows(DateOnly day) =>
        [.. Joined(day).SelectMany(window => _calendar.WithoutLunch(window.From, window.To))];

    private List<(TimeOnly From, TimeOnly To)> Joined(DateOnly day)
    {
        if (day.DayOfWeek == DayOfWeek.Sunday)
        {
            return [];
        }

        // An empty _people list means "nobody holds the ticket", which is not the same as "everyone on it is away":
        // the first counts in the team's hours, the second has no hours that day
        IReadOnlyList<(Guid Id, TimeOnly From, TimeOnly To)> present = _isAway is null ? _people : [.. _people.Where(p => !_isAway(p.Id, day))];

        if (_calendar.IsHoliday(day))
        {
            var onDuty = _calendar.OnHolidayDuty(day);
            var working = _people.Count == 0
                ? (onDuty.Count > 0 ? [(_calendar.WeekdayFrom, _calendar.WeekdayTo)] : [])
                : present.Where(p => onDuty.Contains(p.Id)).Select(p => (p.From, p.To)).ToList();
            return Join(working);
        }

        if (day.DayOfWeek == DayOfWeek.Saturday)
        {
            var duty = _calendar.OnDuty(day);
            return duty.Count > 0 && _calendar.SaturdayFrom is { } from && _calendar.SaturdayTo is { } to
                && (_people.Count == 0 || present.Any(p => duty.Contains(p.Id)))
                ? [(from, to)]
                : [];
        }

        return Join(_people.Count == 0
            ? [(_calendar.WeekdayFrom, _calendar.WeekdayTo)]
            : [.. present.Select(p => (p.From, p.To))]);
    }

    // Two people on one ticket with 08:00-17:00 and 12:00-20:00 give one window, 08:00-20:00
    private static List<(TimeOnly From, TimeOnly To)> Join(List<(TimeOnly From, TimeOnly To)> windows)
    {
        var joined = new List<(TimeOnly From, TimeOnly To)>();
        foreach (var window in windows.OrderBy(w => w.From))
        {
            if (joined.Count > 0 && window.From <= joined[^1].To)
            {
                joined[^1] = (joined[^1].From, window.To > joined[^1].To ? window.To : joined[^1].To);
            }
            else
            {
                joined.Add(window);
            }
        }

        return joined;
    }

    private DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone);

    private DateTime ToUtc(DateTime local)
    {
        // An hour skipped by a clock change does not exist, so the first minute after it is taken
        if (_zone.IsInvalidTime(local))
        {
            local = new DateTime(local.Ticks - (local.Ticks % TimeSpan.TicksPerMinute));
            while (_zone.IsInvalidTime(local))
            {
                local = local.AddMinutes(1);
            }
        }

        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), _zone);
    }
}
