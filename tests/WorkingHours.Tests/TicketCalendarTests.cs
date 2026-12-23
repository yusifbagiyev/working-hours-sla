namespace WorkingHours.Tests;

public class TicketCalendarTests
{
    private static readonly Guid Printer = Guid.NewGuid();
    private static readonly Guid Programs = Guid.NewGuid();
    private static readonly Guid OsInstall = Guid.NewGuid();
    private static readonly Guid Support = Guid.NewGuid();
    private static readonly Guid Diagnostics = Guid.NewGuid();
    private static readonly Guid RemoteHelp = Guid.NewGuid();

    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();

    private readonly WorkCalendar _calendar = new();

    private TicketCalendar Tickets(params StaffMember[] staff) => new(
        _calendar,
        staff,
        [
            new TaskTime(Printer, 60),
            new TaskTime(Programs, 45),
            new TaskTime(OsInstall, 240, Includes: [Programs]),
            new TaskTime(Support, 30, CountsAlone: true),
            new TaskTime(Diagnostics, 20, CountsAlone: true),
            new TaskTime(RemoteHelp, 90, CountsAlone: true, Includes: [Printer]),
        ],
        Baku.Zone);

    [Fact]
    public void A_ticket_without_tasks_gets_the_default_time()
    {
        Assert.Equal(1440, Tickets().TargetMinutes([]));

        _calendar.SetDefaultTaskMinutes(120);

        Assert.Equal(120, Tickets().TargetMinutes([]));
    }

    [Fact]
    public void One_task_gives_its_own_time()
    {
        Assert.Equal(60, Tickets().TargetMinutes([Printer]));
    }

    [Fact]
    public void The_longest_task_counts_in_full_and_the_others_half()
    {
        // 60 + half of 45, rounded up
        Assert.Equal(83, Tickets().TargetMinutes([Programs, Printer]));
    }

    [Fact]
    public void A_task_that_is_part_of_another_one_adds_nothing()
    {
        Assert.Equal(240, Tickets().TargetMinutes([OsInstall, Programs]));
        Assert.Equal(270, Tickets().TargetMinutes([OsInstall, Programs, Printer]));
    }

    [Fact]
    public void An_alone_only_task_adds_nothing_next_to_ordinary_work()
    {
        Assert.Equal(60, Tickets().TargetMinutes([Printer, Support]));
    }

    [Fact]
    public void Alone_only_tasks_count_when_the_ticket_has_nothing_else()
    {
        Assert.Equal(30, Tickets().TargetMinutes([Support]));
        Assert.Equal(40, Tickets().TargetMinutes([Diagnostics, Support]));
    }

    [Fact]
    public void An_alone_only_task_does_not_take_the_task_it_includes_out_with_it()
    {
        Assert.Equal(60, Tickets().TargetMinutes([RemoteHelp, Printer]));
    }

    [Fact]
    public void A_task_missing_from_the_catalogue_counts_as_the_default_time()
    {
        var gone = Guid.NewGuid();

        Assert.Equal(1440, Tickets().TargetMinutes([gone]));
        Assert.Equal(1470, Tickets().TargetMinutes([Printer, gone]));
    }

    [Fact]
    public void A_ticket_nobody_holds_counts_in_the_hours_of_everyone()
    {
        var tickets = Tickets(
            new StaffMember(First, new TimeOnly(8, 0), new TimeOnly(12, 0)),
            new StaffMember(Second, new TimeOnly(15, 0), new TimeOnly(18, 0)));

        Assert.Equal(Baku.Utc(1, 15, 30), tickets.HoursOf([]).After(Baku.Utc(1, 11, 30), 60));
    }

    [Fact]
    public void A_ticket_counts_in_the_hours_of_its_holder_only()
    {
        var tickets = Tickets(
            new StaffMember(First, new TimeOnly(8, 0), new TimeOnly(12, 0)),
            new StaffMember(Second, new TimeOnly(15, 0), new TimeOnly(18, 0)));

        Assert.Equal(Baku.Utc(2, 8, 30), tickets.HoursOf([First]).After(Baku.Utc(1, 11, 30), 60));
    }

    [Fact]
    public void Someone_who_left_the_team_counts_in_the_team_hours()
    {
        var left = Guid.NewGuid();

        Assert.Equal(Baku.Utc(2, 8, 30), Tickets(new StaffMember(First)).HoursOf([left]).After(Baku.Utc(1, 16, 30), 60));
    }

    [Fact]
    public void Days_of_leave_are_taken_from_the_staff_list()
    {
        var tickets = Tickets(new StaffMember(First, LeaveDays: [Baku.Day(2)]), new StaffMember(Second));

        Assert.Equal(Baku.Utc(3, 8, 30), tickets.HoursOf([First]).After(Baku.Utc(1, 16, 30), 60));
        Assert.Equal(Baku.Utc(2, 8, 30), tickets.HoursOf([Second]).After(Baku.Utc(1, 16, 30), 60));
    }
}
