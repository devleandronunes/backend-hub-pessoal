using HubPessoal.Application.Schedule;
using HubPessoal.Domain.Entities;

namespace HubPessoal.UnitTests.Schedule;

public class ScheduleResolverTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateOnly Friday = new(2026, 12, 18);
    private static readonly DateOnly Saturday = new(2026, 12, 19);
    private static readonly DateOnly Dec23 = new(2026, 12, 23);
    private static readonly DateOnly Dec24 = new(2026, 12, 24);

    private readonly Routine _routine;
    private readonly RoutineItem _study;
    private readonly RoutineItem _work;

    public ScheduleResolverTests()
    {
        _routine = new Routine("Rotina A", Monday, Dec23);
        _study = new RoutineItem(
            _routine.Id, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0),
            DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
        _work = new RoutineItem(
            _routine.Id, "Trabalhar", new TimeOnly(10, 0), new TimeOnly(18, 0),
            DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"]);
        _routine.Items.AddRange([_work, _study]);
    }

    [Fact]
    public void ResolveDay_WithoutRoutine_ReturnsAFreeDay()
    {
        var day = ScheduleResolver.ResolveDay(Monday, null, []);

        Assert.Null(day.Routine);
        Assert.Empty(day.Items);
    }

    [Theory]
    [InlineData(2026, 12, 13)]
    [InlineData(2026, 12, 24)]
    public void ResolveDay_OutsideTheRoutinePeriod_ReturnsAFreeDay(int year, int month, int dayOfMonth)
    {
        var day = ScheduleResolver.ResolveDay(new DateOnly(year, month, dayOfMonth), _routine, []);

        Assert.Null(day.Routine);
        Assert.Empty(day.Items);
    }

    [Fact]
    public void ResolveDay_OnAWeekday_ReturnsTheItemsOrderedByTime()
    {
        var day = ScheduleResolver.ResolveDay(Friday, _routine, []);

        Assert.Same(_routine, day.Routine);
        Assert.Equal(["Estudar C#", "Trabalhar"], day.Items.Select(i => i.Name));
    }

    [Fact]
    public void ResolveDay_OnADayWithoutItems_ReturnsTheRoutineAndNoItems()
    {
        var day = ScheduleResolver.ResolveDay(Saturday, _routine, []);

        Assert.Same(_routine, day.Routine);
        Assert.Empty(day.Items);
    }

    [Fact]
    public void ResolveDay_WithoutOccurrence_ReturnsTodoWithoutTask()
    {
        var item = ScheduleResolver.ResolveDay(Monday, _routine, []).Items.Single(i => i.Name == "Estudar C#");

        Assert.Equal(HubTaskStatus.Todo, item.Status);
        Assert.Null(item.TaskId);
        Assert.Null(item.OccurrenceId);
        Assert.Equal(_study.Id, item.ItemId);
        Assert.False(item.IsOverridden);
        Assert.False(item.IsOneOff);
        Assert.Empty(item.Activities);
    }

    [Fact]
    public void ResolveDay_WithoutOccurrence_ReturnsTheTemplatesAsUndoneActivities()
    {
        var item = ScheduleResolver.ResolveDay(Monday, _routine, []).Items.Single(i => i.Name == "Trabalhar");

        Assert.Equal(["Ler e-mail", "Fazer treinamento", "Preencher timesheet"], item.Activities!.Select(a => a.Title));
        Assert.All(item.Activities!, a => Assert.False(a.IsDone));
        Assert.Equal(_work.Activities.Select(a => a.Id), item.Activities!.Select(a => a.Id));
    }

    [Fact]
    public void ResolveDay_WithOccurrence_UsesItsStatusAndTask()
    {
        var taskId = Guid.NewGuid();
        var occurrence = Occurrence.ForItem(_study, Friday);
        occurrence.ChangeStatus(HubTaskStatus.Done);
        occurrence.AssignTask(taskId);

        var item = ScheduleResolver.ResolveDay(Friday, _routine, [occurrence]).Items.Single(i => i.Name == "Estudar C#");

        Assert.Equal(HubTaskStatus.Done, item.Status);
        Assert.Equal(taskId, item.TaskId);
        Assert.Equal(occurrence.Id, item.OccurrenceId);
        Assert.False(item.IsOverridden);
    }

    [Fact]
    public void ResolveDay_WithOccurrenceOfAnotherDate_IgnoresIt()
    {
        var occurrence = Occurrence.ForItem(_study, Friday);
        occurrence.ChangeStatus(HubTaskStatus.Done);

        var item = ScheduleResolver.ResolveDay(Monday, _routine, [occurrence]).Items.Single(i => i.Name == "Estudar C#");

        Assert.Equal(HubTaskStatus.Todo, item.Status);
    }

    [Fact]
    public void ResolveDay_WithOverride_UsesTheNewNameAndTime()
    {
        var occurrence = Occurrence.ForItem(_study, Friday);
        occurrence.ApplyOverride(_study, "Estudar EF Core", new TimeOnly(8, 0), new TimeOnly(9, 30));

        var item = ScheduleResolver.ResolveDay(Friday, _routine, [occurrence]).Items.Single(i => i.ItemId == _study.Id);
        var untouched = ScheduleResolver.ResolveDay(Monday, _routine, [occurrence]).Items.Single(i => i.ItemId == _study.Id);

        Assert.Equal("Estudar EF Core", item.Name);
        Assert.Equal(new TimeOnly(8, 0), item.StartTime);
        Assert.Equal(new TimeOnly(9, 30), item.EndTime);
        Assert.True(item.IsOverridden);
        Assert.Equal("Estudar C#", untouched.Name);
    }

    [Fact]
    public void ResolveDay_WithOverrideEqualToTheItem_IsNotOverridden()
    {
        var occurrence = Occurrence.ForItem(_study, Friday);
        occurrence.ApplyOverride(_study, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0));

        var item = ScheduleResolver.ResolveDay(Friday, _routine, [occurrence]).Items.Single(i => i.ItemId == _study.Id);

        Assert.False(item.IsOverridden);
    }

    [Fact]
    public void ResolveDay_WithCancelledOccurrence_HidesTheItem()
    {
        var occurrence = Occurrence.ForItem(_study, Friday);
        occurrence.Cancel();

        var day = ScheduleResolver.ResolveDay(Friday, _routine, [occurrence]);

        Assert.DoesNotContain(day.Items, i => i.ItemId == _study.Id);
        Assert.Single(day.Items);
    }

    [Fact]
    public void ResolveDay_WithOccurrenceActivities_UsesThemInsteadOfTheTemplates()
    {
        var occurrence = Occurrence.ForItem(_work, Friday);
        occurrence.FindActivity(_work.Activities[0].Id)!.SetDone(true);
        occurrence.AddActivity("Revisar PR");
        _work.Update("Trabalhar", new TimeOnly(10, 0), new TimeOnly(18, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Outra"]);

        var item = ScheduleResolver.ResolveDay(Friday, _routine, [occurrence]).Items.Single(i => i.ItemId == _work.Id);

        Assert.Equal(
            ["Ler e-mail", "Fazer treinamento", "Preencher timesheet", "Revisar PR"],
            item.Activities!.Select(a => a.Title));
        Assert.Equal([true, false, false, false], item.Activities!.Select(a => a.IsDone));
    }

    [Fact]
    public void ResolveDay_MarksOnlyTheActivitiesAddedByTheUserAsExtra()
    {
        var occurrence = Occurrence.ForItem(_work, Friday);
        occurrence.AddActivity("Revisar PR");

        var fromOccurrence = ScheduleResolver.ResolveDay(Friday, _routine, [occurrence]).Items.Single(i => i.ItemId == _work.Id);
        var fromTemplates = ScheduleResolver.ResolveDay(Friday, _routine, []).Items.Single(i => i.ItemId == _work.Id);

        Assert.Equal([false, false, false, true], fromOccurrence.Activities!.Select(a => a.IsExtra));
        Assert.All(fromTemplates.Activities!, a => Assert.False(a.IsExtra));
    }

    [Fact]
    public void ResolveDay_WithOneOff_IncludesItWithItsOwnData()
    {
        var oneOff = Occurrence.OneOff(Friday, "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);

        var day = ScheduleResolver.ResolveDay(Friday, _routine, [oneOff]);

        Assert.Equal(["Dentista", "Estudar C#", "Trabalhar"], day.Items.Select(i => i.Name));
        var item = day.Items[0];
        Assert.True(item.IsOneOff);
        Assert.Equal(oneOff.Id, item.ItemId);
        Assert.Equal(oneOff.Id, item.OccurrenceId);
        Assert.Equal(new TimeOnly(8, 0), item.StartTime);
    }

    [Fact]
    public void ResolveDay_WithOneOffOnAFreeDay_ReturnsItWithoutRoutine()
    {
        var oneOff = Occurrence.OneOff(Dec24, "Ceia", new TimeOnly(20, 0), new TimeOnly(23, 0), RoutineItemKind.Task, [], null);

        var day = ScheduleResolver.ResolveDay(Dec24, _routine, [oneOff]);

        Assert.Null(day.Routine);
        Assert.Single(day.Items);
    }

    [Fact]
    public void ResolveDay_WithCancelledOneOff_HidesIt()
    {
        var oneOff = Occurrence.OneOff(Friday, "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        oneOff.Cancel();

        var day = ScheduleResolver.ResolveDay(Friday, _routine, [oneOff]);

        Assert.DoesNotContain(day.Items, i => i.IsOneOff);
    }

    [Fact]
    public void ResolveDay_WithOneOffOfActivitiesKind_ReturnsItsActivities()
    {
        var oneOff = Occurrence.OneOff(
            Friday, "Mudança", new TimeOnly(14, 0), new TimeOnly(16, 0), RoutineItemKind.Activities, ["Caixas", "Chaves"], null);

        var item = ScheduleResolver.ResolveDay(Friday, _routine, [oneOff]).Items.Single(i => i.IsOneOff);

        Assert.Equal(["Caixas", "Chaves"], item.Activities!.Select(a => a.Title));
    }

    [Fact]
    public void ResolveDay_WithItemsStartingTogether_BreaksTheTieByEndAndName()
    {
        var shortOne = Occurrence.OneOff(Friday, "B curto", new TimeOnly(9, 0), new TimeOnly(9, 30), RoutineItemKind.Task, [], null);
        var sameEnd = Occurrence.OneOff(Friday, "A igual", new TimeOnly(9, 0), new TimeOnly(10, 0), RoutineItemKind.Task, [], null);

        var day = ScheduleResolver.ResolveDay(Friday, _routine, [sameEnd, shortOne]);

        Assert.Equal(["B curto", "A igual", "Estudar C#", "Trabalhar"], day.Items.Select(i => i.Name));
    }
}
