namespace HubPessoal.Domain.Entities;

public static class DaysOfWeekMask
{
    public const int None = 0;
    public const int Weekdays = 31;
    public const int All = 127;

    private static readonly DayOfWeek[] WeekOrder =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday,
        DayOfWeek.Saturday,
        DayOfWeek.Sunday
    ];

    public static int FromDay(DayOfWeek day) => 1 << Array.IndexOf(WeekOrder, day);

    public static int FromDays(IEnumerable<DayOfWeek> days) =>
        days.Aggregate(None, (mask, day) => mask | FromDay(day));

    public static bool Includes(int mask, DayOfWeek day) => (mask & FromDay(day)) != 0;

    public static bool IsValid(int mask) => mask is > 0 and <= All;

    public static List<DayOfWeek> ToDays(int mask) =>
        WeekOrder.Where(day => Includes(mask, day)).ToList();
}
