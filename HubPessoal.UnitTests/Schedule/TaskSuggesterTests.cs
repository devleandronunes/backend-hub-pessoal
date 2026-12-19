using HubPessoal.Application.Schedule;

namespace HubPessoal.UnitTests.Schedule;

public class TaskSuggesterTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 16);

    [Fact]
    public void Pick_WithoutTrails_ReturnsNull()
    {
        Assert.Null(TaskSuggester.Pick(Wednesday, []));
    }

    [Fact]
    public void Pick_ReturnsTheTaskOfTheLatestEarlierDate()
    {
        var monday = Guid.NewGuid();
        var tuesday = Guid.NewGuid();

        var picked = TaskSuggester.Pick(Wednesday, [new(Wednesday.AddDays(-2), monday), new(Wednesday.AddDays(-1), tuesday)]);

        Assert.Equal(tuesday, picked);
    }

    [Fact]
    public void Pick_IgnoresTheSameDayAndLaterDates()
    {
        var sameDay = Guid.NewGuid();
        var later = Guid.NewGuid();

        var picked = TaskSuggester.Pick(Wednesday, [new(Wednesday, sameDay), new(Wednesday.AddDays(1), later)]);

        Assert.Null(picked);
    }

    [Fact]
    public void Pick_DoesNotDependOnTheOrderOfTheTrails()
    {
        var monday = Guid.NewGuid();
        var tuesday = Guid.NewGuid();

        var picked = TaskSuggester.Pick(Wednesday, [new(Wednesday.AddDays(-1), tuesday), new(Wednesday.AddDays(-2), monday)]);

        Assert.Equal(tuesday, picked);
    }
}
