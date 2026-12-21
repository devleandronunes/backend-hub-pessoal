using HubPessoal.Domain.Entities;

namespace HubPessoal.UnitTests.Entities;

public class RoutineItemTests
{
    private static readonly TimeOnly Nine = new(9, 0);
    private static readonly TimeOnly Ten = new(10, 0);

    [Fact]
    public void Constructor_WithActivitiesKind_KeepsTheTitlesInOrder()
    {
        var item = new RoutineItem(
            Guid.NewGuid(), "Trabalhar", Nine, Ten, DaysOfWeekMask.Weekdays,
            RoutineItemKind.Activities, ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"]);

        Assert.Equal(["Ler e-mail", "Fazer treinamento", "Preencher timesheet"], item.ActivityTitles());
        Assert.Equal([0, 1, 2], item.Activities.Select(a => a.Position));
    }

    [Fact]
    public void Constructor_WithTaskKind_DiscardsActivities()
    {
        var item = new RoutineItem(
            Guid.NewGuid(), "Estudar C#", Nine, Ten, DaysOfWeekMask.Weekdays, RoutineItemKind.Task, ["Ignorada"]);

        Assert.Empty(item.Activities);
    }

    [Fact]
    public void Update_ReplacesTheActivities()
    {
        var item = new RoutineItem(
            Guid.NewGuid(), "Trabalhar", Nine, Ten, DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Ler e-mail"]);

        item.Update("Trabalhar", Nine, Ten, DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Fazer treinamento", "Preencher timesheet"]);

        Assert.Equal(["Fazer treinamento", "Preencher timesheet"], item.ActivityTitles());
    }

    [Fact]
    public void Update_ChangingToTaskKind_ClearsTheActivities()
    {
        var item = new RoutineItem(
            Guid.NewGuid(), "Trabalhar", Nine, Ten, DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Ler e-mail"]);

        item.Update("Trabalhar", Nine, Ten, DaysOfWeekMask.Weekdays, RoutineItemKind.Task, ["Ler e-mail"]);

        Assert.Empty(item.Activities);
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, true)]
    [InlineData(DayOfWeek.Friday, true)]
    [InlineData(DayOfWeek.Saturday, false)]
    public void OccursOn_FollowsTheDaysMask(DayOfWeek day, bool expected)
    {
        var item = new RoutineItem(
            Guid.NewGuid(), "Estudar C#", Nine, Ten, DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);

        Assert.Equal(expected, item.OccursOn(day));
    }
}
