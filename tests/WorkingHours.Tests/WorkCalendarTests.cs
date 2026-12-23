namespace WorkingHours.Tests;

public class WorkCalendarTests
{
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();
    private static readonly Guid Third = Guid.NewGuid();

    private readonly WorkCalendar _calendar = new();

    [Fact]
    public void Hours_need_a_start_before_the_end()
    {
        var result = _calendar.SetHours(new TimeOnly(17, 0), new TimeOnly(8, 0), null, null);

        Assert.Equal(CalendarErrors.HoursInvalid, result.Error);
        Assert.Equal(new TimeOnly(8, 0), _calendar.WeekdayFrom);
    }

    [Fact]
    public void Saturday_hours_need_both_times_or_neither()
    {
        var result = _calendar.SetHours(new TimeOnly(8, 0), new TimeOnly(17, 0), new TimeOnly(8, 0), null);

        Assert.Equal(CalendarErrors.HoursInvalid, result.Error);
    }

    [Fact]
    public void The_rotation_starts_on_a_Saturday()
    {
        var result = _calendar.SetSaturdayRotation([First, Second], Baku.Day(5));

        Assert.Equal(CalendarErrors.NotASaturday, result.Error);
    }

    [Fact]
    public void Saturdays_go_in_turn()
    {
        _calendar.SetSaturdayRotation([First, Second, Third], Baku.Day(6));

        Assert.Equal([First], _calendar.OnDuty(Baku.Day(6)));
        Assert.Equal([Second], _calendar.OnDuty(Baku.Day(13)));
        Assert.Equal([Third], _calendar.OnDuty(Baku.Day(20)));
        Assert.Equal([First], _calendar.OnDuty(Baku.Day(27)));
    }

    [Fact]
    public void A_Saturday_before_the_rotation_start_still_has_a_turn()
    {
        _calendar.SetSaturdayRotation([First, Second, Third], Baku.Day(6));

        Assert.Equal([Third], _calendar.OnDuty(new DateOnly(2027, 2, 27)));
    }

    [Fact]
    public void People_picked_for_a_Saturday_replace_the_turn()
    {
        _calendar.SetSaturdayRotation([First, Second], Baku.Day(6));
        _calendar.SetSaturdayDuty(Baku.Day(6), [Second, Third]);

        Assert.Equal([Second, Third], _calendar.OnDuty(Baku.Day(6)));
        Assert.Equal([Second], _calendar.OnDuty(Baku.Day(13)));
    }

    [Fact]
    public void An_empty_pick_makes_the_Saturday_a_day_off()
    {
        _calendar.SetSaturdayRotation([First, Second], Baku.Day(6));
        _calendar.SetSaturdayDuty(Baku.Day(6), []);

        Assert.Empty(_calendar.OnDuty(Baku.Day(6)));
    }

    [Fact]
    public void Saturday_duty_is_for_a_Saturday()
    {
        var result = _calendar.SetSaturdayDuty(Baku.Day(5), [First]);

        Assert.Equal(CalendarErrors.NotASaturday, result.Error);
    }

    [Fact]
    public void Nobody_is_on_duty_without_Saturday_hours()
    {
        _calendar.SetSaturdayRotation([First], Baku.Day(6));
        _calendar.SetHours(new TimeOnly(8, 0), new TimeOnly(17, 0), null, null);

        Assert.Empty(_calendar.OnDuty(Baku.Day(6)));
    }

    [Fact]
    public void Holidays_are_kept_sorted_and_unique()
    {
        _calendar.SetHolidays([Baku.Day(8), Baku.Day(2), Baku.Day(8)]);

        Assert.Equal([Baku.Day(2), Baku.Day(8)], _calendar.Holidays);
    }

    [Fact]
    public void Holiday_duty_is_for_a_holiday()
    {
        var result = _calendar.SetHolidayDuty(Baku.Day(2), [First]);

        Assert.Equal(CalendarErrors.NotAHoliday, result.Error);
    }

    [Fact]
    public void Removing_a_holiday_removes_its_duty()
    {
        _calendar.SetHolidays([Baku.Day(2)]);
        _calendar.SetHolidayDuty(Baku.Day(2), [First]);

        _calendar.SetHolidays([]);
        _calendar.SetHolidays([Baku.Day(2)]);

        Assert.Empty(_calendar.OnHolidayDuty(Baku.Day(2)));
    }

    [Theory]
    [InlineData("08:00", "17:00", "08:00-13:00 14:00-17:00")]
    [InlineData("08:00", "12:00", "08:00-12:00")]
    [InlineData("14:00", "17:00", "14:00-17:00")]
    [InlineData("12:00", "13:30", "12:00-13:00")]
    [InlineData("13:30", "15:00", "14:00-15:00")]
    [InlineData("13:00", "14:00", "")]
    public void Lunch_is_cut_out_of_a_window(string from, string to, string expected)
    {
        var windows = _calendar.WithoutLunch(TimeOnly.Parse(from), TimeOnly.Parse(to));

        Assert.Equal(expected, string.Join(" ", windows.Select(w => $"{w.From:HH\\:mm}-{w.To:HH\\:mm}")));
    }

    [Fact]
    public void A_weekday_shift_is_the_persons_own_hours_or_the_teams()
    {
        Assert.Equal((new TimeOnly(8, 0), new TimeOnly(17, 0)), _calendar.ShiftOf(First, Baku.Day(1), null, null));
        Assert.Equal((new TimeOnly(10, 0), new TimeOnly(19, 0)), _calendar.ShiftOf(First, Baku.Day(1), new TimeOnly(10, 0), new TimeOnly(19, 0)));
    }

    [Fact]
    public void There_is_no_shift_on_a_Sunday_a_holiday_or_a_day_of_leave()
    {
        _calendar.SetHolidays([Baku.Day(2)]);

        Assert.Null(_calendar.ShiftOf(First, Baku.Day(7), null, null));
        Assert.Null(_calendar.ShiftOf(First, Baku.Day(2), null, null));
        Assert.Null(_calendar.ShiftOf(First, Baku.Day(3), null, null, [Baku.Day(3)]));
    }

    [Fact]
    public void A_Saturday_shift_is_only_for_the_person_on_duty()
    {
        _calendar.SetSaturdayDuty(Baku.Day(6), [First]);

        Assert.Equal((new TimeOnly(8, 0), new TimeOnly(12, 0)), _calendar.ShiftOf(First, Baku.Day(6), null, null));
        Assert.Null(_calendar.ShiftOf(Second, Baku.Day(6), null, null));
    }

    [Fact]
    public void A_holiday_shift_is_only_for_the_person_picked_and_leave_still_wins()
    {
        _calendar.SetHolidays([Baku.Day(2)]);
        _calendar.SetHolidayDuty(Baku.Day(2), [First]);

        Assert.Equal((new TimeOnly(8, 0), new TimeOnly(17, 0)), _calendar.ShiftOf(First, Baku.Day(2), null, null));
        Assert.Null(_calendar.ShiftOf(First, Baku.Day(2), null, null, [Baku.Day(2)]));
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(43200, true)]
    [InlineData(43201, false)]
    public void The_default_task_time_has_limits(int minutes, bool accepted)
    {
        Assert.Equal(accepted, _calendar.SetDefaultTaskMinutes(minutes).IsSuccess);
    }
}
