# Working hours and ticket deadlines

This is the part of Fix.az that decides when a support ticket is due. Fix.az is a ticket system I built for a
company's IT support team. The system itself is private, so I cut this part out to be read on its own. It has no
database and no web layer, only the rules and their tests.

## The problem

A ticket opened on Friday at 16:30 with four hours of work in it is not late on Friday at 20:30. Nobody was at work.
The deadline has to be counted in the hours when the people on the ticket actually work, and those hours differ from
person to person and from week to week.

## The rules

- The team has weekday hours, 08:00 to 17:00 by default, and a lunch break that never counts.
- A person may have their own hours. Two people on one ticket with 08:00-17:00 and 12:00-20:00 give it one window,
  08:00-20:00.
- Saturdays are worked by the people on duty. They take turns, and a single Saturday can be given to someone else.
  A Saturday counts for a ticket only if one of its people is on duty that day.
- Sundays never count. A holiday counts only for the people picked to work on it.
- A day of leave or sickness adds no hours, even on a Saturday or a holiday the person was picked for.
- A ticket nobody holds yet counts in the hours of the whole team.
- A ticket's time is the time of its tasks. The longest task counts in full and every other one half, so picking
  several similar tasks for one job does not buy more time. A task that is already part of another task on the same
  ticket adds nothing.
- When 80% of the time has passed, the people on the ticket are warned once. When the due time passes, the target is
  missed. If a longer task moves the due time ahead again, the miss is cleared.
- A ticket solved on time and reopened later gets its whole window again. One solved late stays late.

## Example

```
dotnet run --project samples/Demo
```

One ticket, opened on Friday 5 March 2027 at 16:30 with a four-hour task. Monday the 8th is a holiday.

```
held by the person on Saturday duty           due Sat 06.03 11:30, warning Sat 06.03 10:42
held by a colleague who is off on Saturday    due Tue 09.03 11:30, warning Tue 09.03 10:42
held by both                                  due Sat 06.03 11:30, warning Sat 06.03 10:42
```

## Where to look

- `WorkCalendar.cs` holds the settings: hours, lunch, Saturday duty and rotation, holidays.
- `WorkingTime.cs` does the arithmetic. `After` gives the moment that is N working minutes after a start, and
  `MinutesBetween` goes the other way.
- `TaskRuleBook.cs` adds up the times of a ticket's tasks.
- `TicketCalendar.cs` puts the calendar, the staff and the tasks together for one ticket.
- `Ticket.cs` keeps the due time, the warning and the miss.
- `HolidayList.cs` reads holidays the way an administrator types them, for example `20.03.2027 - 24.03.2027`.

The tests are the most exact description of the rules. Each test name is one rule.

```
dotnet test
```

It needs the .NET 10 SDK.

## What is not here

In the full system a background job goes over the open tickets once a minute. It calls `RestampSla`, `EvaluateSla`
and `WarnSla` on each one, saves what changed and sends the notifications. That job, the database and the pages
are not part of this repository.

Two limits are worth knowing:

- Working hours are wall-clock hours. The system runs in Baku, where clocks do not change. In a time zone with
  daylight saving a due time that would fall into the skipped hour moves to the end of it.
- If nobody works in the next 400 days, the due time is counted by the clock, so that a ticket always has one.

There is no licence file. The code is published to be read.
