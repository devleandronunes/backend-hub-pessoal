using HubPessoal.Domain.Entities;

namespace HubPessoal.UnitTests.Entities;

public class OccurrenceTests
{
    private static readonly DateOnly Friday = new(2026, 12, 18);

    private static RoutineItem WorkItem() => new(
        Guid.NewGuid(), "Trabalhar", new TimeOnly(10, 0), new TimeOnly(18, 0), DaysOfWeekMask.Weekdays,
        RoutineItemKind.Activities, ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"]);

    private static RoutineItem StudyItem() => new(
        Guid.NewGuid(), "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays,
        RoutineItemKind.Task, []);

    [Fact]
    public void ForItem_StartsAsTodoWithoutTask()
    {
        var item = StudyItem();

        var occurrence = Occurrence.ForItem(item, Friday);

        Assert.Equal(item.Id, occurrence.RoutineItemId);
        Assert.Equal(Friday, occurrence.Date);
        Assert.Equal(HubTaskStatus.Todo, occurrence.Status);
        Assert.Null(occurrence.TaskId);
        Assert.False(occurrence.IsCancelled);
        Assert.Empty(occurrence.Activities);
    }

    [Fact]
    public void ForItem_CopiesTheTemplatesRememberingTheirIds()
    {
        var item = WorkItem();

        var occurrence = Occurrence.ForItem(item, Friday);

        Assert.Equal(["Ler e-mail", "Fazer treinamento", "Preencher timesheet"], occurrence.Activities.Select(a => a.Title));
        Assert.Equal(item.Activities.Select(a => a.Id), occurrence.Activities.Select(a => a.TemplateId!.Value));
        Assert.All(occurrence.Activities, a => Assert.False(a.IsDone));
        Assert.Empty(item.Activities.Select(t => t.Id).Intersect(occurrence.Activities.Select(a => a.Id)));
    }

    [Fact]
    public void ForItem_IsNotAffectedByLaterChangesInTheTemplates()
    {
        var item = WorkItem();
        var occurrence = Occurrence.ForItem(item, Friday);

        item.Update("Trabalhar", new TimeOnly(10, 0), new TimeOnly(18, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Nova"]);

        Assert.Equal(3, occurrence.Activities.Count);
    }

    [Fact]
    public void FindActivity_AcceptsTheActivityIdOrTheTemplateId()
    {
        var item = WorkItem();
        var occurrence = Occurrence.ForItem(item, Friday);
        var activity = occurrence.Activities[1];

        Assert.Same(activity, occurrence.FindActivity(activity.Id));
        Assert.Same(activity, occurrence.FindActivity(activity.TemplateId!.Value));
        Assert.Null(occurrence.FindActivity(Guid.NewGuid()));
    }

    [Fact]
    public void AddActivity_GoesToTheEndOfTheList()
    {
        var occurrence = Occurrence.ForItem(WorkItem(), Friday);

        var extra = occurrence.AddActivity("Revisar PR");

        Assert.Equal(3, extra.Position);
        Assert.Null(extra.TemplateId);
        Assert.Equal(4, occurrence.Activities.Count);
    }

    [Fact]
    public void AddActivity_OnAnEmptyOccurrence_StartsAtPositionZero()
    {
        var occurrence = Occurrence.ForItem(StudyItem(), Friday);

        Assert.Equal(0, occurrence.AddActivity("Primeira").Position);
    }

    [Fact]
    public void RemoveActivity_RemovesOnlyTheRequestedOne()
    {
        var occurrence = Occurrence.ForItem(WorkItem(), Friday);
        var removedId = occurrence.Activities[0].Id;

        Assert.True(occurrence.RemoveActivity(removedId));
        Assert.False(occurrence.RemoveActivity(removedId));
        Assert.Equal(2, occurrence.Activities.Count);
    }

    [Fact]
    public void ApplyOverride_StoresOnlyTheValuesThatDifferFromTheItem()
    {
        var item = StudyItem();
        var occurrence = Occurrence.ForItem(item, Friday);

        occurrence.ApplyOverride(item, "Estudar C#", new TimeOnly(8, 0), new TimeOnly(10, 0));

        Assert.Null(occurrence.Name);
        Assert.Equal(new TimeOnly(8, 0), occurrence.StartTime);
        Assert.Null(occurrence.EndTime);
    }

    [Fact]
    public void OneOff_WithTaskKind_KeepsTheTask()
    {
        var taskId = Guid.NewGuid();

        var occurrence = Occurrence.OneOff(Friday, "Dentista", new TimeOnly(8, 0), new TimeOnly(9, 0), RoutineItemKind.Task, ["Ignorada"], taskId);

        Assert.Null(occurrence.RoutineItemId);
        Assert.Equal(taskId, occurrence.TaskId);
        Assert.Empty(occurrence.Activities);
    }

    [Fact]
    public void OneOff_WithActivitiesKind_KeepsTheActivitiesAndDropsTheTask()
    {
        var occurrence = Occurrence.OneOff(
            Friday, "Mudança", new TimeOnly(8, 0), new TimeOnly(9, 0), RoutineItemKind.Activities, ["Caixas", "Chaves"], Guid.NewGuid());

        Assert.Null(occurrence.TaskId);
        Assert.Equal(["Caixas", "Chaves"], occurrence.Activities.Select(a => a.Title));
        Assert.Equal([0, 1], occurrence.Activities.Select(a => a.Position));
    }
}
