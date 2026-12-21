using HubPessoal.Domain.Entities;

namespace HubPessoal.UnitTests.Entities;

public class RoutineTests
{
    private static readonly DateOnly Dec14 = new(2026, 12, 14);
    private static readonly DateOnly Dec23 = new(2026, 12, 23);
    private static readonly DateOnly Dec24 = new(2026, 12, 24);

    [Theory]
    [InlineData(2026, 12, 13, false)]
    [InlineData(2026, 12, 14, true)]
    [InlineData(2026, 12, 20, true)]
    [InlineData(2026, 12, 23, true)]
    [InlineData(2026, 12, 24, false)]
    public void Contains_UsesAnInclusiveRange(int year, int month, int day, bool expected)
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);

        Assert.Equal(expected, routine.Contains(new DateOnly(year, month, day)));
    }

    [Fact]
    public void Contains_WithoutEndDate_NeverExpires()
    {
        var routine = new Routine("Rotina A", Dec14, null);

        Assert.True(routine.Contains(new DateOnly(2040, 1, 1)));
        Assert.False(routine.Contains(Dec14.AddDays(-1)));
    }

    [Fact]
    public void Overlaps_WithTheDayAfterTheEnd_ReturnsFalse()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);

        Assert.False(routine.Overlaps(Dec24, null));
    }

    [Fact]
    public void Overlaps_SharingOnlyTheLastDay_ReturnsTrue()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);

        Assert.True(routine.Overlaps(Dec23, Dec24));
    }

    [Fact]
    public void Overlaps_WithRangeInsideTheRoutine_ReturnsTrue()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);

        Assert.True(routine.Overlaps(new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 18)));
    }

    [Fact]
    public void Overlaps_WithRangeThatContainsTheRoutine_ReturnsTrue()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);

        Assert.True(routine.Overlaps(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)));
    }

    [Fact]
    public void Overlaps_WithOpenEndedRangeBeforeTheRoutine_ReturnsTrue()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);

        Assert.True(routine.Overlaps(new DateOnly(2026, 1, 1), null));
    }

    [Fact]
    public void Overlaps_WhenTheRoutineIsOpenEnded_ReturnsTrueForAnyLaterRange()
    {
        var routine = new Routine("Rotina A", Dec14, null);

        Assert.True(routine.Overlaps(new DateOnly(2030, 1, 1), new DateOnly(2030, 1, 2)));
        Assert.False(routine.Overlaps(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void Duplicate_CopiesItemsAndActivitiesWithNewIds()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);
        var study = new RoutineItem(routine.Id, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
        var work = new RoutineItem(
            routine.Id, "Trabalhar", new TimeOnly(10, 0), new TimeOnly(18, 0), DaysOfWeekMask.Weekdays,
            RoutineItemKind.Activities, ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"]);
        routine.Items.AddRange([study, work]);
        var itemMap = new Dictionary<Guid, Guid>();

        var copy = routine.Duplicate("Rotina B", Dec24, null, itemMap);

        Assert.NotEqual(routine.Id, copy.Id);
        Assert.Equal("Rotina B", copy.Name);
        Assert.Equal(Dec24, copy.StartDate);
        Assert.Null(copy.EndDate);
        Assert.Equal(2, copy.Items.Count);
        Assert.All(copy.Items, item => Assert.Equal(copy.Id, item.RoutineId));
        Assert.Equal(routine.Items.Select(i => i.Id).Order(), itemMap.Keys.Order());
        Assert.DoesNotContain(copy.Items, item => itemMap.ContainsKey(item.Id));
        var copiedWork = copy.Items.Single(i => i.Name == "Trabalhar");
        Assert.Equal(itemMap[work.Id], copiedWork.Id);
        Assert.Equal(["Ler e-mail", "Fazer treinamento", "Preencher timesheet"], copiedWork.ActivityTitles());
        Assert.All(copiedWork.Activities, a => Assert.Equal(copiedWork.Id, a.RoutineItemId));
        Assert.Empty(work.Activities.Select(a => a.Id).Intersect(copiedWork.Activities.Select(a => a.Id)));
    }

    [Fact]
    public void Duplicate_DoesNotChangeTheSource()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);
        routine.Items.Add(new RoutineItem(routine.Id, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []));

        routine.Duplicate("Rotina B", Dec24, null);

        Assert.Single(routine.Items);
        Assert.Equal(Dec23, routine.EndDate);
    }
}
