namespace WorkingHours;

public interface ITicketEvent
{
    Guid TicketId { get; }

    DateTime OccurredAtUtc { get; }
}

public sealed record TicketSlaBreached(Guid TicketId, DateTime OccurredAtUtc) : ITicketEvent;

public sealed record TicketSlaWarning(Guid TicketId, DateTime OccurredAtUtc) : ITicketEvent;

/// <summary>
/// The deadline side of a helpdesk ticket: when it is due, whether the target is missed and when to warn.
/// </summary>
public sealed class Ticket
{
    // The people on the ticket are warned when this share of its time has passed
    public const double SlaWarnShare = 0.8;

    private readonly List<ITicketEvent> _events = [];

    private Ticket(Guid id, DateTime openedAtUtc)
    {
        Id = id;
        OpenedAtUtc = openedAtUtc;
    }

    public Guid Id { get; }

    public DateTime OpenedAtUtc { get; }

    public DateTime? ResolvedAtUtc { get; private set; }

    public bool IsOpen => ResolvedAtUtc is null;

    public DateTime? ResolutionDueAtUtc { get; private set; }

    public bool ResolutionBreached { get; private set; }

    // Null once the warning is sent or no longer needed
    public DateTime? ResolutionWarnAtUtc { get; private set; }

    // Set when a ticket solved on time is reopened. Null means the clock starts at the opening
    public DateTime? SlaClockFromUtc { get; private set; }

    public IReadOnlyList<ITicketEvent> Events => _events;

    public static Ticket Open(DateTime nowUtc) => new(Guid.CreateVersion7(), nowUtc);

    // Called when the ticket is created and whenever its tasks change
    public void ApplySla(int resolutionMinutes, WorkingTime hours, DateTime nowUtc)
    {
        var start = SlaClockFromUtc ?? OpenedAtUtc;
        ResolutionDueAtUtc = hours.After(start, resolutionMinutes);

        // New tasks mean a new time, so the warning is due again
        ResolutionWarnAtUtc = hours.After(start, resolutionMinutes * SlaWarnShare);
        EvaluateSla(nowUtc);
    }

    /// <summary>
    /// Brings the due time in line with the calendar and the tasks as they are now. In the full system a job calls
    /// this for every open ticket once a minute, so no other code has to know about the calendar.
    /// </summary>
    public bool RestampSla(int resolutionMinutes, WorkingTime hours, DateTime nowUtc)
    {
        var start = SlaClockFromUtc ?? OpenedAtUtc;
        var due = hours.After(start, resolutionMinutes);

        // The miss is compared too, because the due time can stay the same while the clock passes it
        if (due == ResolutionDueAtUtc && ResolutionBreached == (ResolvedAtUtc ?? nowUtc) > due)
        {
            return false;
        }

        ResolutionDueAtUtc = due;

        // Only a warning still to come moves. One already sent stays sent
        if (ResolutionWarnAtUtc is not null)
        {
            ResolutionWarnAtUtc = hours.After(start, resolutionMinutes * SlaWarnShare);
        }

        EvaluateSla(nowUtc);
        return true;
    }

    // A solved ticket follows its tasks too. Nothing is announced here, because it is the past
    public bool RestampFinishedSla(int resolutionMinutes, WorkingTime hours)
    {
        if (ResolvedAtUtc is not { } resolved || ResolutionDueAtUtc is null)
        {
            return false;
        }

        var due = hours.After(SlaClockFromUtc ?? OpenedAtUtc, resolutionMinutes);
        var missed = resolved > due;
        if (due == ResolutionDueAtUtc && missed == ResolutionBreached)
        {
            return false;
        }

        ResolutionDueAtUtc = due;
        ResolutionBreached = missed;
        ResolutionWarnAtUtc = null;
        return true;
    }

    public bool WarnSla(DateTime nowUtc)
    {
        if (ResolutionWarnAtUtc is not { } warnAt || warnAt > nowUtc)
        {
            return false;
        }

        ResolutionWarnAtUtc = null;

        // A solved ticket needs no warning, and a missed target has its own notice
        if (IsOpen && !ResolutionBreached && ResolutionDueAtUtc > nowUtc)
        {
            _events.Add(new TicketSlaWarning(Id, nowUtc));
        }

        return true;
    }

    /// <summary>
    /// The target is missed while the due time is behind the ticket. If a longer task moves the due time ahead,
    /// the miss is cleared, and if that time passes too it is a new miss and is announced again.
    /// </summary>
    public bool EvaluateSla(DateTime nowUtc)
    {
        if (ResolutionDueAtUtc is not { } due || ResolutionBreached == (ResolvedAtUtc ?? nowUtc) > due)
        {
            return false;
        }

        ResolutionBreached = !ResolutionBreached;
        if (ResolutionBreached)
        {
            _events.Add(new TicketSlaBreached(Id, nowUtc));
        }

        return true;
    }

    public void Resolve(DateTime nowUtc)
    {
        ResolvedAtUtc = nowUtc;
        ResolutionWarnAtUtc = null;
        EvaluateSla(nowUtc);
    }

    /// <summary>
    /// A ticket solved on time gets its whole window again, so the reopen itself is not a miss. One solved late
    /// stays late. The new window is counted by the clock here and the next RestampSla puts it in working time.
    /// </summary>
    public void Reopen(DateTime nowUtc)
    {
        if (!ResolutionBreached && ResolutionDueAtUtc is { } due)
        {
            var window = due - (SlaClockFromUtc ?? OpenedAtUtc);
            SlaClockFromUtc = nowUtc;
            ResolutionDueAtUtc = nowUtc + window;
            ResolutionWarnAtUtc = nowUtc + (window * SlaWarnShare);
        }

        ResolvedAtUtc = null;
        EvaluateSla(nowUtc);
    }
}
