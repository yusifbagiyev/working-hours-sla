namespace WorkingHours.Tests;

public class WorkingTimeTests
{
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();

    private readonly WorkCalendar _calendar = new();

    private WorkingTime HoursOf(params Guid[] people) =>
        new(_calendar, people.Select(id => (id, (TimeOnly?)null, (TimeOnly?)null)), Baku.Zone);

    [Fact]
    public void Counts_minutes_inside_one_day()
    {
        Assert.Equal(Baku.Utc(1, 11), HoursOf(First).After(Baku.Utc(1, 9), 120));
    }

    [Fact]
    public void Lunch_is_not_working_time()
    {
        Assert.Equal(Baku.Utc(1, 14, 30), HoursOf(First).After(Baku.Utc(1, 12, 30), 60));
    }

    [Fact]
    public void What_does_not_fit_in_the_evening_moves_to_the_next_morning()
    {
        Assert.Equal(Baku.Utc(2, 8, 30), HoursOf(First).After(Baku.Utc(1, 16, 30), 60));
    }

    [Fact]
    public void A_ticket_opened_before_work_starts_counting_when_work_starts()
    {
        Assert.Equal(Baku.Utc(1, 8, 30), HoursOf(First).After(Baku.Utc(1, 6), 30));
    }

    [Fact]
    public void Sunday_never_counts()
    {
        Assert.Equal(Baku.Utc(8, 8, 30), HoursOf(First).After(Baku.Utc(7, 10), 30));
    }

    [Fact]
    public void Saturday_is_skipped_when_nobody_on_the_ticket_is_on_duty()
    {
        _calendar.SetSaturdayDuty(Baku.Day(6), [Second]);

        Assert.Equal(Baku.Utc(8, 8, 30), HoursOf(First).After(Baku.Utc(5, 16, 30), 60));
    }

    [Fact]
    public void Saturday_counts_for_the_person_on_duty()
    {
        _calendar.SetSaturdayDuty(Baku.Day(6), [Second]);

        Assert.Equal(Baku.Utc(6, 8, 30), HoursOf(Second).After(Baku.Utc(5, 16, 30), 60));
    }

    [Fact]
    public void Saturday_counts_when_one_of_two_people_is_on_duty()
    {
        _calendar.SetSaturdayDuty(Baku.Day(6), [Second]);

        Assert.Equal(Baku.Utc(6, 8, 30), HoursOf(First, Second).After(Baku.Utc(5, 16, 30), 60));
    }

    [Fact]
    public void Saturday_follows_the_rotation_when_nobody_is_picked()
    {
        _calendar.SetSaturdayRotation([First, Second], Baku.Day(6));

        Assert.Equal(Baku.Utc(6, 8, 30), HoursOf(First).After(Baku.Utc(5, 16, 30), 60));
        Assert.Equal(Baku.Utc(8, 8, 30), HoursOf(Second).After(Baku.Utc(5, 16, 30), 60));
    }

    [Fact]
    public void A_holiday_is_skipped()
    {
        _calendar.SetHolidays([Baku.Day(2)]);

        Assert.Equal(Baku.Utc(3, 8, 30), HoursOf(First).After(Baku.Utc(1, 16, 30), 60));
    }

    [Fact]
    public void A_holiday_counts_only_for_the_person_picked_to_work_on_it()
    {
        _calendar.SetHolidays([Baku.Day(2)]);
        _calendar.SetHolidayDuty(Baku.Day(2), [First]);

        Assert.Equal(Baku.Utc(2, 8, 30), HoursOf(First).After(Baku.Utc(1, 16, 30), 60));
        Assert.Equal(Baku.Utc(3, 8, 30), HoursOf(Second).After(Baku.Utc(1, 16, 30), 60));
    }

    [Fact]
    public void A_persons_own_hours_replace_the_team_hours()
    {
        var hours = new WorkingTime(_calendar, [(First, new TimeOnly(10, 0), new TimeOnly(19, 0))], Baku.Zone);

        Assert.Equal(Baku.Utc(1, 11), hours.After(Baku.Utc(1, 8), 60));
    }

    [Fact]
    public void Overlapping_hours_of_two_people_are_one_window()
    {
        var hours = new WorkingTime(
            _calendar,
            [(First, null, null), (Second, new TimeOnly(12, 0), new TimeOnly(20, 0))],
            Baku.Zone);

        Assert.Equal(Baku.Utc(1, 18, 30), hours.After(Baku.Utc(1, 16, 30), 120));
    }

    [Fact]
    public void Hours_that_do_not_overlap_leave_a_gap()
    {
        var hours = new WorkingTime(
            _calendar,
            [(First, new TimeOnly(8, 0), new TimeOnly(12, 0)), (Second, new TimeOnly(15, 0), new TimeOnly(18, 0))],
            Baku.Zone);

        Assert.Equal(Baku.Utc(1, 15, 30), hours.After(Baku.Utc(1, 11, 30), 60));
    }

    [Fact]
    public void A_person_on_leave_adds_no_hours()
    {
        bool FirstIsAwayOnTuesday(Guid id, DateOnly day) => id == First && day == Baku.Day(2);
        var alone = new WorkingTime(_calendar, [(First, null, null)], Baku.Zone, FirstIsAwayOnTuesday);
        var together = new WorkingTime(_calendar, [(First, null, null), (Second, null, null)], Baku.Zone, FirstIsAwayOnTuesday);

        Assert.Equal(Baku.Utc(3, 8, 30), alone.After(Baku.Utc(1, 16, 30), 60));
        Assert.Equal(Baku.Utc(2, 8, 30), together.After(Baku.Utc(1, 16, 30), 60));
    }

    [Fact]
    public void Leave_wins_over_Saturday_duty()
    {
        _calendar.SetSaturdayDuty(Baku.Day(6), [First]);
        var hours = new WorkingTime(_calendar, [(First, null, null)], Baku.Zone, (_, day) => day == Baku.Day(6));

        Assert.Equal(Baku.Utc(8, 8, 30), hours.After(Baku.Utc(5, 16, 30), 60));
    }

    [Fact]
    public void A_ticket_nobody_holds_counts_in_the_team_hours()
    {
        _calendar.SetSaturdayDuty(Baku.Day(6), [Second]);

        Assert.Equal(Baku.Utc(2, 8, 30), HoursOf().After(Baku.Utc(1, 16, 30), 60));
        Assert.Equal(Baku.Utc(6, 8, 30), HoursOf().After(Baku.Utc(5, 16, 30), 60));
    }

    [Fact]
    public void Without_any_working_hours_the_minutes_are_counted_by_the_clock()
    {
        var hours = new WorkingTime(_calendar, [(First, null, null)], Baku.Zone, (_, _) => true);

        Assert.Equal(Baku.Utc(1, 10, 30), hours.After(Baku.Utc(1, 9), 90));
    }

    [Fact]
    public void MinutesBetween_counts_only_working_time()
    {
        // Friday 16:00-17:00 and Monday 08:00-09:00
        Assert.Equal(120, HoursOf(First).MinutesBetween(Baku.Utc(5, 16), Baku.Utc(8, 9)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(45)]
    [InlineData(240)]
    [InlineData(600)]
    [InlineData(1440)]
    [InlineData(5000)]
    public void MinutesBetween_gives_back_what_After_added(int minutes)
    {
        var hours = HoursOf(First);
        var from = Baku.Utc(1, 10, 15);

        Assert.Equal(minutes, hours.MinutesBetween(from, hours.After(from, minutes)), precision: 3);
    }

    [Fact]
    public void MinutesBetween_is_zero_when_the_end_is_not_after_the_start()
    {
        Assert.Equal(0, HoursOf(First).MinutesBetween(Baku.Utc(1, 11), Baku.Utc(1, 10)));
    }

    [Fact]
    public void A_due_time_inside_an_hour_skipped_by_a_clock_change_moves_to_the_end_of_it()
    {
        // In Israel the clocks go from 02:00 to 03:00 on Friday 26 March 2027, a working day
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        Assert.True(zone.IsInvalidTime(new DateTime(2027, 3, 26, 2, 30, 0)));
        var night = new WorkCalendar();
        night.SetHours(new TimeOnly(1, 0), new TimeOnly(5, 0), null, null);
        night.SetLunch(null, null);
        var hours = new WorkingTime(night, [], zone);
        var from = TimeZoneInfo.ConvertTimeToUtc(new DateTime(2027, 3, 26, 1, 30, 0), zone);

        var due = hours.After(from, 60);

        Assert.Equal(new DateTime(2027, 3, 26, 3, 0, 0), TimeZoneInfo.ConvertTimeFromUtc(due, zone));
    }
}
