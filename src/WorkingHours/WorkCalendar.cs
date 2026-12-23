namespace WorkingHours;

/// <summary>
/// When the helpdesk works: the weekday hours, the Saturday hours with the people on duty, the lunch break and the
/// holidays. Sunday is always off. Times are local, in the team's time zone.
/// </summary>
public sealed class WorkCalendar
{
    public const int StartingTaskMinutes = 1440;

    public const int MinTaskMinutes = 15;

    public const int MaxTaskMinutes = 43200;

    private readonly Dictionary<DateOnly, List<Guid>> _saturdayDuty = [];
    private readonly Dictionary<DateOnly, List<Guid>> _holidayDuty = [];
    private List<Guid> _saturdayRotation = [];
    private List<DateOnly> _holidays = [];

    public TimeOnly WeekdayFrom { get; private set; } = new(8, 0);

    public TimeOnly WeekdayTo { get; private set; } = new(17, 0);

    // Null when nobody works on Saturdays
    public TimeOnly? SaturdayFrom { get; private set; } = new(8, 0);

    public TimeOnly? SaturdayTo { get; private set; } = new(12, 0);

    public TimeOnly? LunchFrom { get; private set; } = new(13, 0);

    public TimeOnly? LunchTo { get; private set; } = new(14, 0);

    // The working minutes of a ticket that has no task yet
    public int DefaultTaskMinutes { get; private set; } = StartingTaskMinutes;

    // These people take Saturdays in turn: the first on RotationStart, the next a week later
    public IReadOnlyList<Guid> SaturdayRotation => _saturdayRotation;

    public DateOnly? RotationStart { get; private set; }

    public IReadOnlyList<DateOnly> Holidays => _holidays;

    public Result SetHours(TimeOnly weekdayFrom, TimeOnly weekdayTo, TimeOnly? saturdayFrom, TimeOnly? saturdayTo)
    {
        if (weekdayFrom >= weekdayTo || saturdayFrom.HasValue != saturdayTo.HasValue || saturdayFrom >= saturdayTo)
        {
            return CalendarErrors.HoursInvalid;
        }

        WeekdayFrom = weekdayFrom;
        WeekdayTo = weekdayTo;
        SaturdayFrom = saturdayFrom;
        SaturdayTo = saturdayTo;
        return Result.Success();
    }

    public Result SetLunch(TimeOnly? from, TimeOnly? to)
    {
        if (from.HasValue != to.HasValue || from >= to)
        {
            return CalendarErrors.HoursInvalid;
        }

        LunchFrom = from;
        LunchTo = to;
        return Result.Success();
    }

    public Result SetSaturdayRotation(IReadOnlyList<Guid> people, DateOnly? start)
    {
        if (start is { DayOfWeek: not DayOfWeek.Saturday })
        {
            return CalendarErrors.NotASaturday;
        }

        _saturdayRotation = [.. people.Distinct()];
        RotationStart = _saturdayRotation.Count == 0 ? null : start;
        return Result.Success();
    }

    // Replaces the rotation for one Saturday. An empty list makes it a day off
    public Result SetSaturdayDuty(DateOnly saturday, IReadOnlyCollection<Guid> people)
    {
        if (saturday.DayOfWeek != DayOfWeek.Saturday)
        {
            return CalendarErrors.NotASaturday;
        }

        _saturdayDuty[saturday] = [.. people.Distinct()];
        return Result.Success();
    }

    public void SetHolidays(IReadOnlyCollection<DateOnly> days)
    {
        _holidays = [.. days.Distinct().Order()];

        // Duty written for a day that is no longer a holiday means nothing
        foreach (var day in _holidayDuty.Keys.Where(day => !_holidays.Contains(day)).ToList())
        {
            _holidayDuty.Remove(day);
        }
    }

    public Result SetHolidayDuty(DateOnly day, IReadOnlyCollection<Guid> people)
    {
        if (!_holidays.Contains(day))
        {
            return CalendarErrors.NotAHoliday;
        }

        _holidayDuty[day] = [.. people.Distinct()];
        return Result.Success();
    }

    public Result SetDefaultTaskMinutes(int minutes)
    {
        if (minutes is < MinTaskMinutes or > MaxTaskMinutes)
        {
            return CalendarErrors.TaskMinutesInvalid;
        }

        DefaultTaskMinutes = minutes;
        return Result.Success();
    }

    public bool IsHoliday(DateOnly day) => _holidays.Contains(day);

    public IReadOnlyList<Guid> OnHolidayDuty(DateOnly day) =>
        _holidayDuty.TryGetValue(day, out var people) ? people : [];

    public IReadOnlyList<Guid> OnDuty(DateOnly saturday)
    {
        if (SaturdayFrom is null || saturday.DayOfWeek != DayOfWeek.Saturday)
        {
            return [];
        }

        if (_saturdayDuty.TryGetValue(saturday, out var picked))
        {
            return picked;
        }

        return DutyByTurn(saturday) is { } turn ? [turn] : [];
    }

    // Nobody works during lunch, so a window comes back as zero, one or two pieces
    public IEnumerable<(TimeOnly From, TimeOnly To)> WithoutLunch(TimeOnly from, TimeOnly to)
    {
        if (LunchFrom is not { } lunchFrom || LunchTo is not { } lunchTo || lunchTo <= from || lunchFrom >= to)
        {
            yield return (from, to);
            yield break;
        }

        if (lunchFrom > from)
        {
            yield return (from, lunchFrom);
        }

        if (lunchTo < to)
        {
            yield return (lunchTo, to);
        }
    }

    // One person's hours on a day, or null on a day off
    public (TimeOnly From, TimeOnly To)? ShiftOf(Guid userId, DateOnly day, TimeOnly? ownFrom, TimeOnly? ownTo, IReadOnlyCollection<DateOnly>? leaveDays = null)
    {
        // Leave wins over the roster: a person on leave is off even on a Saturday or a holiday they were picked for
        if (day.DayOfWeek == DayOfWeek.Sunday || leaveDays?.Contains(day) == true)
        {
            return null;
        }

        if (IsHoliday(day))
        {
            return OnHolidayDuty(day).Contains(userId) ? (ownFrom ?? WeekdayFrom, ownTo ?? WeekdayTo) : null;
        }

        if (day.DayOfWeek == DayOfWeek.Saturday)
        {
            return OnDuty(day).Contains(userId) && SaturdayFrom is { } from && SaturdayTo is { } to ? (from, to) : null;
        }

        return (ownFrom ?? WeekdayFrom, ownTo ?? WeekdayTo);
    }

    private Guid? DutyByTurn(DateOnly saturday)
    {
        if (_saturdayRotation.Count == 0 || RotationStart is not { } start)
        {
            return null;
        }

        // The remainder is taken twice so that a Saturday before the start still gets a valid turn
        var weeks = (saturday.DayNumber - start.DayNumber) / 7;
        var turn = ((weeks % _saturdayRotation.Count) + _saturdayRotation.Count) % _saturdayRotation.Count;
        return _saturdayRotation[turn];
    }
}
