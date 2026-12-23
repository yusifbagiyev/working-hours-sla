namespace WorkingHours;

/// <summary>An expected failure. It is returned, not thrown.</summary>
public sealed record Error(string Code, string Message);

public sealed class Result
{
    private Result(Error? error) => Error = error;

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static implicit operator Result(Error error) => new(error);
}

public static class CalendarErrors
{
    public static readonly Error HoursInvalid =
        new("Calendar.HoursInvalid", "Give both times, the start before the end.");

    public static readonly Error NotASaturday =
        new("Calendar.NotASaturday", "Pick a Saturday.");

    public static readonly Error NotAHoliday =
        new("Calendar.NotAHoliday", "That day is not among the holidays.");

    public static readonly Error TaskMinutesInvalid =
        new("Calendar.TaskMinutesInvalid", "The time must be from 15 to 43200 minutes.");
}
