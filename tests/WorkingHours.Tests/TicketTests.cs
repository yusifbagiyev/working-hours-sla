namespace WorkingHours.Tests;

public class TicketTests
{
    private readonly WorkCalendar _calendar = new();

    // The team's hours: 08:00-17:00 with lunch from 13:00 to 14:00
    private WorkingTime Hours => new(_calendar, [], Baku.Zone);

    // Opened on Monday at 09:00 with 300 working minutes: due at 15:00, warning at 13:00
    private Ticket FiveHourTicket()
    {
        var ticket = Ticket.Open(Baku.Utc(1, 9));
        ticket.ApplySla(300, Hours, Baku.Utc(1, 9));
        return ticket;
    }

    [Fact]
    public void The_due_time_and_the_warning_are_stamped_in_working_time()
    {
        var ticket = FiveHourTicket();

        Assert.Equal(Baku.Utc(1, 15), ticket.ResolutionDueAtUtc);
        Assert.Equal(Baku.Utc(1, 13), ticket.ResolutionWarnAtUtc);
        Assert.False(ticket.ResolutionBreached);
    }

    [Fact]
    public void The_target_is_missed_once_the_due_time_has_passed()
    {
        var ticket = FiveHourTicket();

        Assert.False(ticket.EvaluateSla(Baku.Utc(1, 15)));
        Assert.True(ticket.EvaluateSla(Baku.Utc(1, 15, 1)));
        Assert.False(ticket.EvaluateSla(Baku.Utc(1, 16)));

        Assert.True(ticket.ResolutionBreached);
        Assert.IsType<TicketSlaBreached>(Assert.Single(ticket.Events));
    }

    [Fact]
    public void A_ticket_solved_in_time_never_misses_its_target()
    {
        var ticket = FiveHourTicket();

        ticket.Resolve(Baku.Utc(1, 14, 30));

        Assert.False(ticket.EvaluateSla(Baku.Utc(3, 10)));
        Assert.False(ticket.ResolutionBreached);
        Assert.Empty(ticket.Events);
    }

    [Fact]
    public void A_ticket_solved_late_misses_its_target()
    {
        var ticket = FiveHourTicket();

        ticket.Resolve(Baku.Utc(1, 16));

        Assert.True(ticket.ResolutionBreached);
        Assert.IsType<TicketSlaBreached>(Assert.Single(ticket.Events));
    }

    [Fact]
    public void The_warning_is_raised_once()
    {
        var ticket = FiveHourTicket();

        Assert.False(ticket.WarnSla(Baku.Utc(1, 12, 59)));
        Assert.True(ticket.WarnSla(Baku.Utc(1, 13)));
        Assert.False(ticket.WarnSla(Baku.Utc(1, 13, 30)));

        Assert.IsType<TicketSlaWarning>(Assert.Single(ticket.Events));
    }

    [Fact]
    public void A_solved_ticket_is_not_warned_about()
    {
        var ticket = FiveHourTicket();
        ticket.Resolve(Baku.Utc(1, 10));

        Assert.False(ticket.WarnSla(Baku.Utc(1, 13)));
        Assert.Empty(ticket.Events);
    }

    [Fact]
    public void A_missed_target_gets_the_miss_notice_and_no_warning()
    {
        var ticket = FiveHourTicket();
        ticket.EvaluateSla(Baku.Utc(1, 16));

        Assert.True(ticket.WarnSla(Baku.Utc(1, 16)));

        Assert.Null(ticket.ResolutionWarnAtUtc);
        Assert.IsType<TicketSlaBreached>(Assert.Single(ticket.Events));
    }

    [Fact]
    public void A_longer_task_moves_the_due_time_ahead_and_clears_the_miss()
    {
        var ticket = Ticket.Open(Baku.Utc(1, 9));
        ticket.ApplySla(60, Hours, Baku.Utc(1, 9));
        ticket.EvaluateSla(Baku.Utc(1, 10, 30));
        Assert.True(ticket.ResolutionBreached);

        Assert.True(ticket.RestampSla(300, Hours, Baku.Utc(1, 10, 30)));

        Assert.Equal(Baku.Utc(1, 15), ticket.ResolutionDueAtUtc);
        Assert.False(ticket.ResolutionBreached);
    }

    [Fact]
    public void A_second_miss_is_announced_again()
    {
        var ticket = Ticket.Open(Baku.Utc(1, 9));
        ticket.ApplySla(60, Hours, Baku.Utc(1, 9));
        ticket.EvaluateSla(Baku.Utc(1, 10, 30));
        ticket.RestampSla(300, Hours, Baku.Utc(1, 10, 30));

        ticket.EvaluateSla(Baku.Utc(1, 15, 30));

        Assert.Equal(2, ticket.Events.OfType<TicketSlaBreached>().Count());
    }

    [Fact]
    public void Restamping_changes_nothing_while_the_calendar_is_the_same()
    {
        var ticket = FiveHourTicket();

        Assert.False(ticket.RestampSla(300, Hours, Baku.Utc(1, 11)));
    }

    [Fact]
    public void Restamping_follows_a_holiday_added_later()
    {
        var ticket = Ticket.Open(Baku.Utc(1, 16, 30));
        ticket.ApplySla(60, Hours, Baku.Utc(1, 16, 30));
        Assert.Equal(Baku.Utc(2, 8, 30), ticket.ResolutionDueAtUtc);

        _calendar.SetHolidays([Baku.Day(2)]);

        Assert.True(ticket.RestampSla(60, Hours, Baku.Utc(1, 16, 45)));
        Assert.Equal(Baku.Utc(3, 8, 30), ticket.ResolutionDueAtUtc);
    }

    [Fact]
    public void Restamping_notices_a_due_time_that_has_passed()
    {
        var ticket = FiveHourTicket();

        Assert.True(ticket.RestampSla(300, Hours, Baku.Utc(1, 16)));

        Assert.True(ticket.ResolutionBreached);
    }

    [Fact]
    public void Restamping_does_not_bring_back_a_warning_already_sent()
    {
        var ticket = FiveHourTicket();
        ticket.WarnSla(Baku.Utc(1, 13));

        ticket.RestampSla(600, Hours, Baku.Utc(1, 13, 30));

        Assert.Null(ticket.ResolutionWarnAtUtc);
    }

    [Fact]
    public void A_ticket_solved_on_time_gets_its_window_again_when_reopened()
    {
        var ticket = Ticket.Open(Baku.Utc(1, 9));
        ticket.ApplySla(120, Hours, Baku.Utc(1, 9));
        ticket.Resolve(Baku.Utc(1, 10));

        ticket.Reopen(Baku.Utc(2, 10));
        ticket.RestampSla(120, Hours, Baku.Utc(2, 10));

        Assert.True(ticket.IsOpen);
        Assert.False(ticket.ResolutionBreached);
        Assert.Equal(Baku.Utc(2, 10), ticket.SlaClockFromUtc);
        Assert.Equal(Baku.Utc(2, 12), ticket.ResolutionDueAtUtc);
        Assert.Equal(Baku.Utc(2, 11, 36), ticket.ResolutionWarnAtUtc);
    }

    [Fact]
    public void A_ticket_solved_late_stays_late_when_reopened()
    {
        var ticket = Ticket.Open(Baku.Utc(1, 9));
        ticket.ApplySla(120, Hours, Baku.Utc(1, 9));
        ticket.Resolve(Baku.Utc(1, 12));

        ticket.Reopen(Baku.Utc(2, 10));

        Assert.True(ticket.IsOpen);
        Assert.True(ticket.ResolutionBreached);
        Assert.Null(ticket.SlaClockFromUtc);
        Assert.Equal(Baku.Utc(1, 11), ticket.ResolutionDueAtUtc);
    }

    [Fact]
    public void A_solved_ticket_follows_its_tasks_without_a_notice()
    {
        var ticket = FiveHourTicket();
        ticket.Resolve(Baku.Utc(1, 14));

        Assert.True(ticket.RestampFinishedSla(120, Hours));
        Assert.False(ticket.RestampFinishedSla(120, Hours));

        Assert.Equal(Baku.Utc(1, 11), ticket.ResolutionDueAtUtc);
        Assert.True(ticket.ResolutionBreached);
        Assert.Empty(ticket.Events);
    }

    [Fact]
    public void An_open_ticket_is_not_restamped_as_a_finished_one()
    {
        Assert.False(FiveHourTicket().RestampFinishedSla(120, Hours));
    }
}
