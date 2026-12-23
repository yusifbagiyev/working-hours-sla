namespace WorkingHours.Tests;

public class HolidayListTests
{
    [Fact]
    public void Reads_single_dates_and_runs()
    {
        var days = HolidayList.Parse("01.01.2027, 20.03.2027 - 22.03.2027\n9.5.2027");

        Assert.Equal(
            [new DateOnly(2027, 1, 1), new DateOnly(2027, 3, 20), new DateOnly(2027, 3, 21), new DateOnly(2027, 3, 22), new DateOnly(2027, 5, 9)],
            days);
    }

    [Fact]
    public void Empty_text_is_an_empty_list()
    {
        Assert.Empty(HolidayList.Parse("  \n ")!);
    }

    [Theory]
    [InlineData("tomorrow")]
    [InlineData("08.03")]
    [InlineData("2027-03-08")]
    [InlineData("24.03.2027 - 20.03.2027")]
    [InlineData("01.03.2027 - 01.04.2027")]
    public void Refuses_what_is_not_a_date_or_a_run(string text)
    {
        Assert.Null(HolidayList.Parse(text));
    }

    [Fact]
    public void A_run_may_be_31_days_long()
    {
        Assert.Equal(31, HolidayList.Parse("01.03.2027 - 31.03.2027")!.Count);
    }

    [Fact]
    public void Days_in_a_row_are_written_as_one_line()
    {
        var text = HolidayList.Format([new DateOnly(2027, 3, 21), new DateOnly(2027, 1, 1), new DateOnly(2027, 3, 20), new DateOnly(2027, 3, 22)]);

        Assert.Equal("01.01.2027\n20.03.2027 - 22.03.2027", text);
    }

    [Fact]
    public void A_long_run_is_split_so_that_the_text_can_be_read_back()
    {
        var days = Enumerable.Range(0, 40).Select(i => new DateOnly(2027, 6, 1).AddDays(i)).ToList();

        var text = HolidayList.Format(days);

        Assert.Equal(2, text.Split('\n').Length);
        Assert.Equal(days, HolidayList.Parse(text));
    }
}
