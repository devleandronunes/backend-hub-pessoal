using HubPessoal.Domain.Entities;

namespace HubPessoal.UnitTests.Entities;

public class DaysOfWeekMaskTests
{
    [Theory]
    [InlineData(DayOfWeek.Monday, 1)]
    [InlineData(DayOfWeek.Tuesday, 2)]
    [InlineData(DayOfWeek.Wednesday, 4)]
    [InlineData(DayOfWeek.Thursday, 8)]
    [InlineData(DayOfWeek.Friday, 16)]
    [InlineData(DayOfWeek.Saturday, 32)]
    [InlineData(DayOfWeek.Sunday, 64)]
    public void FromDay_UsesMondayAsTheFirstBit(DayOfWeek day, int expected)
    {
        Assert.Equal(expected, DaysOfWeekMask.FromDay(day));
    }

    [Fact]
    public void FromDays_WithMondayToFriday_Returns31()
    {
        var mask = DaysOfWeekMask.FromDays(
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday]);

        Assert.Equal(DaysOfWeekMask.Weekdays, mask);
    }

    [Fact]
    public void FromDays_WithRepeatedDays_CountsEachDayOnce()
    {
        var mask = DaysOfWeekMask.FromDays([DayOfWeek.Friday, DayOfWeek.Friday, DayOfWeek.Monday]);

        Assert.Equal(17, mask);
    }

    [Fact]
    public void ToDays_ReturnsDaysInWeekOrderStartingOnMonday()
    {
        var days = DaysOfWeekMask.ToDays(DaysOfWeekMask.FromDays([DayOfWeek.Sunday, DayOfWeek.Wednesday, DayOfWeek.Monday]));

        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Sunday], days);
    }

    [Fact]
    public void ToDays_AfterFromDays_RoundTripsEveryCombination()
    {
        for (var mask = 1; mask <= DaysOfWeekMask.All; mask++)
        {
            Assert.Equal(mask, DaysOfWeekMask.FromDays(DaysOfWeekMask.ToDays(mask)));
        }
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, true)]
    [InlineData(DayOfWeek.Friday, true)]
    [InlineData(DayOfWeek.Saturday, false)]
    [InlineData(DayOfWeek.Sunday, false)]
    public void Includes_WithWeekdaysMask_MatchesOnlyMondayToFriday(DayOfWeek day, bool expected)
    {
        Assert.Equal(expected, DaysOfWeekMask.Includes(DaysOfWeekMask.Weekdays, day));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(127, true)]
    [InlineData(128, false)]
    [InlineData(-1, false)]
    public void IsValid_AcceptsOnlyMasksBetween1And127(int mask, bool expected)
    {
        Assert.Equal(expected, DaysOfWeekMask.IsValid(mask));
    }
}
