namespace WorkingHours;

// WorkFrom and WorkTo are the person's own weekday hours. Null means the team's hours
public sealed record StaffMember(Guid Id, TimeOnly? WorkFrom = null, TimeOnly? WorkTo = null, IReadOnlyCollection<DateOnly>? LeaveDays = null);

public sealed record TaskTime(Guid Id, int Minutes, bool CountsAlone = false, IReadOnlyCollection<Guid>? Includes = null);

/// <summary>
/// Makes a ticket's working time and its target minutes from the calendar, the staff and the tasks.
/// </summary>
public sealed class TicketCalendar
{
    private readonly WorkCalendar _calendar;
    private readonly Dictionary<Guid, StaffMember> _staff;
    private readonly Dictionary<Guid, TaskTime> _tasks;
    private readonly TimeZoneInfo _zone;
    private readonly Func<Guid, DateOnly, bool>? _isAway;

    public TicketCalendar(WorkCalendar calendar, IEnumerable<StaffMember> staff, IEnumerable<TaskTime> tasks, TimeZoneInfo zone)
    {
        _calendar = calendar;
        _staff = staff.ToDictionary(person => person.Id);
        _tasks = tasks.ToDictionary(task => task.Id);
        _zone = zone;

        var leave = _staff.Values
            .Where(person => person.LeaveDays is { Count: > 0 })
            .ToDictionary(person => person.Id, person => person.LeaveDays!.ToHashSet());
        if (leave.Count > 0)
        {
            _isAway = (id, day) => leave.TryGetValue(id, out var days) && days.Contains(day);
        }
    }

    public WorkingTime HoursOf(IReadOnlyList<Guid> people)
    {
        // Someone who left the team keeps counting in the team's hours on the tickets they still hold
        var holders = people
            .Select(id => _staff.TryGetValue(id, out var person)
                ? (person.Id, person.WorkFrom, person.WorkTo)
                : (id, (TimeOnly?)null, (TimeOnly?)null))
            .ToList();

        // While nobody holds the ticket, anyone on shift may take it
        var everyone = _staff.Values.Select(person => (person.Id, person.WorkFrom, person.WorkTo));
        return new WorkingTime(_calendar, holders.Count > 0 ? holders : everyone, _zone, _isAway);
    }

    // A ticket without tasks gets the default time, and so does a task that is gone from the catalogue.
    // This way a ticket always has a target
    public int TargetMinutes(IReadOnlyList<Guid> taskIds)
    {
        var fallback = _calendar.DefaultTaskMinutes;
        if (taskIds.Count == 0)
        {
            return fallback;
        }

        var rules = new TaskRuleBook(_tasks.Values
            .Where(task => taskIds.Contains(task.Id))
            .ToDictionary(task => task.Id, task => new TaskRule(task.CountsAlone, task.Includes ?? [])));
        var target = rules.TargetMinutes([.. taskIds.Select(id => (
            id,
            _tasks.TryGetValue(id, out var task) && task.Minutes > 0 ? task.Minutes : fallback))]);
        return target > 0 ? target : fallback;
    }
}
