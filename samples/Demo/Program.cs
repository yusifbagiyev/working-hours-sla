using System.Globalization;
using WorkingHours;

// One ticket, opened on Friday 5 March 2027 at 16:30 with a task that takes four working hours.
// The due time depends on who holds it and on what the calendar says about the days in between.

var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Baku");
var onDuty = Guid.NewGuid();
var colleague = Guid.NewGuid();
var install = Guid.NewGuid();

var calendar = new WorkCalendar();
calendar.SetSaturdayDuty(new DateOnly(2027, 3, 6), [onDuty]);
calendar.SetHolidays(HolidayList.Parse("08.03.2027")!);

var tickets = new TicketCalendar(
    calendar,
    staff: [new StaffMember(onDuty), new StaffMember(colleague)],
    tasks: [new TaskTime(install, Minutes: 240)],
    zone);

var opened = TimeZoneInfo.ConvertTimeToUtc(new DateTime(2027, 3, 5, 16, 30, 0), zone);
var minutes = tickets.TargetMinutes([install]);

Show("held by the person on Saturday duty", [onDuty]);
Show("held by a colleague who is off on Saturday", [colleague]);
Show("held by both", [onDuty, colleague]);

void Show(string who, IReadOnlyList<Guid> people)
{
    var ticket = Ticket.Open(opened);
    ticket.ApplySla(minutes, tickets.HoursOf(people), opened);

    var due = TimeZoneInfo.ConvertTimeFromUtc(ticket.ResolutionDueAtUtc!.Value, zone);
    var warn = TimeZoneInfo.ConvertTimeFromUtc(ticket.ResolutionWarnAtUtc!.Value, zone);
    Console.WriteLine($"{who,-45} due {Text(due)}, warning {Text(warn)}");
}

static string Text(DateTime local) => local.ToString("ddd dd.MM HH:mm", CultureInfo.InvariantCulture);
