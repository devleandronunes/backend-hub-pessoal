using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Schedule;
using HubPessoal.Application.Services;
using HubPessoal.Domain.Entities;
using Moq;

namespace HubPessoal.UnitTests.Services;

public class ScheduleServiceTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateOnly Tuesday = new(2026, 12, 15);
    private static readonly DateOnly Wednesday = new(2026, 12, 16);
    private static readonly DateOnly Friday = new(2026, 12, 18);
    private static readonly DateOnly Saturday = new(2026, 12, 19);

    private readonly Mock<IRoutineRepository> _routineRepository = new();
    private readonly Mock<IOccurrenceRepository> _occurrenceRepository = new();
    private readonly Mock<IHubTaskRepository> _taskRepository = new();
    private readonly List<Occurrence> _stored = [];
    private readonly Routine _routine;
    private readonly RoutineItem _study;
    private readonly RoutineItem _work;
    private readonly ScheduleService _sut;

    public ScheduleServiceTests()
    {
        _routine = new Routine("Rotina A", Monday, new DateOnly(2026, 12, 23));
        _study = new RoutineItem(
            _routine.Id, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0),
            DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
        _work = new RoutineItem(
            _routine.Id, "Trabalhar", new TimeOnly(10, 0), new TimeOnly(18, 0),
            DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"]);
        _routine.Items.AddRange([_study, _work]);

        _routineRepository.Setup(r => r.GetOverlappingAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>())).ReturnsAsync([_routine]);
        _routineRepository.Setup(r => r.GetActiveOnAsync(It.IsAny<DateOnly>()))
            .ReturnsAsync((DateOnly date) => _routine.Contains(date) ? _routine : null);

        _occurrenceRepository.Setup(r => r.GetByDateRangeAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>()))
            .ReturnsAsync((DateOnly from, DateOnly to) => _stored.Where(o => o.Date >= from && o.Date <= to).ToList());
        _occurrenceRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid id) => _stored.FirstOrDefault(o => o.Id == id));
        _occurrenceRepository.Setup(r => r.GetByItemAndDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>()))
            .ReturnsAsync((Guid itemId, DateOnly date) => _stored.FirstOrDefault(o => o.RoutineItemId == itemId && o.Date == date));
        _occurrenceRepository.Setup(r => r.AddAsync(It.IsAny<Occurrence>()))
            .Callback((Occurrence occurrence) => _stored.Add(occurrence))
            .Returns(Task.CompletedTask);

        _taskRepository.Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids) => _tasks.Where(t => ids.Contains(t.Id)).ToList());
        _taskRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid id) => _tasks.FirstOrDefault(t => t.Id == id));

        _sut = new ScheduleService(_routineRepository.Object, _occurrenceRepository.Object, _taskRepository.Object);
    }

    private readonly List<HubTask> _tasks = [];

    private HubTask AddTask(string title, HubTaskStatus status = HubTaskStatus.Todo)
    {
        var task = new HubTask(title, string.Empty, null);
        task.ChangeStatus(status);
        _tasks.Add(task);
        return task;
    }

    [Theory]
    [InlineData(2026, 12, 14, 2026, 12, 20, true)]
    [InlineData(2026, 12, 14, 2026, 12, 14, true)]
    [InlineData(2026, 12, 1, 2026, 12, 31, true)]
    [InlineData(2026, 12, 1, 2027, 1, 1, false)]
    [InlineData(2026, 12, 20, 2026, 12, 14, false)]
    public void IsValidWindow_AcceptsUpTo31DaysInOrder(int fy, int fm, int fd, int ty, int tm, int td, bool expected)
    {
        Assert.Equal(expected, ScheduleService.IsValidWindow(new DateOnly(fy, fm, fd), new DateOnly(ty, tm, td)));
    }

    [Fact]
    public async Task GetWindowAsync_ReturnsOneDayPerDateIncludingTheEmptyOnes()
    {
        var days = await _sut.GetWindowAsync(Monday, new DateOnly(2026, 12, 20));

        Assert.Equal(7, days.Count);
        Assert.All(days.Take(5), d => Assert.Equal(2, d.Items.Count));
        Assert.All(days.Skip(5), d => Assert.Empty(d.Items));
        Assert.All(days, d => Assert.Same(_routine, d.Routine));
    }

    [Fact]
    public async Task GetWindowAsync_WithoutRoutine_ReturnsDaysWithoutRoutine()
    {
        _routineRepository.Setup(r => r.GetOverlappingAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>())).ReturnsAsync([]);

        var days = await _sut.GetWindowAsync(Monday, Tuesday);

        Assert.All(days, d => Assert.Null(d.Routine));
        Assert.All(days, d => Assert.Empty(d.Items));
    }

    [Fact]
    public async Task GetWindowAsync_SuggestsTheTaskOfTheTuesdayOccurrenceOnWednesday()
    {
        var p2 = AddTask("P2");
        var tuesday = Occurrence.ForItem(_study, Tuesday);
        tuesday.AssignTask(p2.Id);
        _stored.Add(tuesday);

        var days = await _sut.GetWindowAsync(Monday, Friday);

        var wednesdayStudy = days.Single(d => d.Date == Wednesday).Items.Single(i => i.Item.ItemId == _study.Id);
        Assert.Equal(p2.Id, wednesdayStudy.SuggestedTask!.Id);
        Assert.Null(wednesdayStudy.Task);
        var tuesdayStudy = days.Single(d => d.Date == Tuesday).Items.Single(i => i.Item.ItemId == _study.Id);
        Assert.Equal(p2.Id, tuesdayStudy.Task!.Id);
        Assert.Null(tuesdayStudy.SuggestedTask);
        var mondayStudy = days.Single(d => d.Date == Monday).Items.Single(i => i.Item.ItemId == _study.Id);
        Assert.Null(mondayStudy.SuggestedTask);
    }

    [Fact]
    public async Task GetWindowAsync_DoesNotSuggestADoneTask()
    {
        var p2 = AddTask("P2", HubTaskStatus.Done);
        var tuesday = Occurrence.ForItem(_study, Tuesday);
        tuesday.AssignTask(p2.Id);
        _stored.Add(tuesday);

        var days = await _sut.GetWindowAsync(Monday, Friday);

        var wednesdayStudy = days.Single(d => d.Date == Wednesday).Items.Single(i => i.Item.ItemId == _study.Id);
        Assert.Null(wednesdayStudy.SuggestedTask);
    }

    [Fact]
    public async Task GetWindowAsync_UsesTheTrailBeforeTheWindowWhenTheWindowHasNone()
    {
        var p1 = AddTask("P1");
        _occurrenceRepository.Setup(r => r.GetLatestTaskTrailAsync("Estudar C#", Wednesday))
            .ReturnsAsync(new TaskTrail(new DateOnly(2026, 12, 11), p1.Id));

        var days = await _sut.GetWindowAsync(Wednesday, Friday);

        var wednesdayStudy = days.First().Items.Single(i => i.Item.ItemId == _study.Id);
        Assert.Equal(p1.Id, wednesdayStudy.SuggestedTask!.Id);
    }

    [Fact]
    public async Task GetWindowAsync_PrefersTheMostRecentTrailBetweenWindowAndPast()
    {
        var old = AddTask("P1");
        var recent = AddTask("P2");
        var tuesday = Occurrence.ForItem(_study, Tuesday);
        tuesday.AssignTask(recent.Id);
        _stored.Add(tuesday);
        _occurrenceRepository.Setup(r => r.GetLatestTaskTrailAsync("Estudar C#", Monday))
            .ReturnsAsync(new TaskTrail(new DateOnly(2026, 12, 11), old.Id));

        var days = await _sut.GetWindowAsync(Monday, Friday);

        Assert.Equal(old.Id, days.Single(d => d.Date == Monday).Items.Single(i => i.Item.ItemId == _study.Id).SuggestedTask!.Id);
        Assert.Equal(recent.Id, days.Single(d => d.Date == Tuesday).Items.Single(i => i.Item.ItemId == _study.Id).Task!.Id);
        Assert.Equal(recent.Id, days.Single(d => d.Date == Wednesday).Items.Single(i => i.Item.ItemId == _study.Id).SuggestedTask!.Id);
    }

    [Fact]
    public async Task GetWindowAsync_DoesNotSuggestForActivitiesItemsOrOneOffs()
    {
        var p1 = AddTask("P1");
        _occurrenceRepository.Setup(r => r.GetLatestTaskTrailAsync(It.IsAny<string>(), It.IsAny<DateOnly>()))
            .ReturnsAsync(new TaskTrail(new DateOnly(2026, 12, 11), p1.Id));
        _stored.Add(Occurrence.OneOff(Wednesday, "Dentista", new TimeOnly(8, 0), new TimeOnly(9, 0), RoutineItemKind.Task, [], null));

        var days = await _sut.GetWindowAsync(Wednesday, Wednesday);

        var items = days.Single().Items;
        Assert.Null(items.Single(i => i.Item.ItemId == _work.Id).SuggestedTask);
        Assert.Null(items.Single(i => i.Item.IsOneOff).SuggestedTask);
        Assert.NotNull(items.Single(i => i.Item.ItemId == _study.Id).SuggestedTask);
    }

    [Fact]
    public async Task GetWindowAsync_WhenTheSuggestedTaskNoLongerExists_SuggestsNothing()
    {
        _occurrenceRepository.Setup(r => r.GetLatestTaskTrailAsync(It.IsAny<string>(), It.IsAny<DateOnly>()))
            .ReturnsAsync(new TaskTrail(new DateOnly(2026, 12, 11), Guid.NewGuid()));

        var days = await _sut.GetWindowAsync(Wednesday, Wednesday);

        Assert.Null(days.Single().Items.Single(i => i.Item.ItemId == _study.Id).SuggestedTask);
    }

    [Fact]
    public async Task ChangeStatusAsync_CreatesTheOccurrenceOnDemand()
    {
        var (result, item) = await _sut.ChangeStatusAsync(Friday, _study.Id, HubTaskStatus.Done);

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.Equal(HubTaskStatus.Done, item!.Item.Status);
        Assert.NotNull(item.Item.OccurrenceId);
        _occurrenceRepository.Verify(r => r.AddAsync(It.IsAny<Occurrence>()), Times.Once);
        _occurrenceRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task ChangeStatusAsync_WithExistingOccurrence_DoesNotCreateAnotherOne()
    {
        var existing = Occurrence.ForItem(_study, Friday);
        _stored.Add(existing);

        var (result, item) = await _sut.ChangeStatusAsync(Friday, _study.Id, HubTaskStatus.InProgress);

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.Equal(existing.Id, item!.Item.OccurrenceId);
        _occurrenceRepository.Verify(r => r.AddAsync(It.IsAny<Occurrence>()), Times.Never);
    }

    [Fact]
    public async Task ChangeStatusAsync_DoesNotTouchTheTaskStatus()
    {
        var task = AddTask("P2");
        var existing = Occurrence.ForItem(_study, Friday);
        existing.AssignTask(task.Id);
        _stored.Add(existing);

        var (_, item) = await _sut.ChangeStatusAsync(Friday, _study.Id, HubTaskStatus.Done);

        Assert.Equal(HubTaskStatus.Done, item!.Item.Status);
        Assert.Equal(HubTaskStatus.Todo, item.Task!.Status);
    }

    [Fact]
    public async Task ChangeStatusAsync_OnADayTheItemDoesNotOccur_ReturnsItemNotFound()
    {
        var (result, item) = await _sut.ChangeStatusAsync(Saturday, _study.Id, HubTaskStatus.Done);

        Assert.Equal(ScheduleOperationResult.ItemNotFound, result);
        Assert.Null(item);
        _occurrenceRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task ChangeStatusAsync_WithUnknownItem_ReturnsItemNotFound()
    {
        var (result, _) = await _sut.ChangeStatusAsync(Friday, Guid.NewGuid(), HubTaskStatus.Done);

        Assert.Equal(ScheduleOperationResult.ItemNotFound, result);
    }

    [Fact]
    public async Task ChangeStatusAsync_OnACancelledOccurrence_ReturnsItemNotFound()
    {
        var cancelled = Occurrence.ForItem(_study, Friday);
        cancelled.Cancel();
        _stored.Add(cancelled);

        var (result, _) = await _sut.ChangeStatusAsync(Friday, _study.Id, HubTaskStatus.Done);

        Assert.Equal(ScheduleOperationResult.ItemNotFound, result);
    }

    [Fact]
    public async Task ChangeStatusAsync_ForAOneOffUsesTheOccurrenceIdAsTheItemId()
    {
        var oneOff = Occurrence.OneOff(Friday, "Dentista", new TimeOnly(8, 0), new TimeOnly(9, 0), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var (result, item) = await _sut.ChangeStatusAsync(Friday, oneOff.Id, HubTaskStatus.Done);

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.Equal(HubTaskStatus.Done, item!.Item.Status);
        Assert.True(item.Item.IsOneOff);
    }

    [Fact]
    public async Task ChangeStatusAsync_ForAOneOffOnAnotherDate_ReturnsItemNotFound()
    {
        var oneOff = Occurrence.OneOff(Friday, "Dentista", new TimeOnly(8, 0), new TimeOnly(9, 0), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var (result, _) = await _sut.ChangeStatusAsync(Monday, oneOff.Id, HubTaskStatus.Done);

        Assert.Equal(ScheduleOperationResult.ItemNotFound, result);
    }

    [Fact]
    public async Task SetTaskAsync_AssignsTheTask()
    {
        var task = AddTask("P2");

        var (result, item) = await _sut.SetTaskAsync(Friday, _study.Id, task.Id);

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.Equal(task.Id, item!.Task!.Id);
    }

    [Fact]
    public async Task SetTaskAsync_WithNullTask_ClearsIt()
    {
        var task = AddTask("P2");
        var existing = Occurrence.ForItem(_study, Friday);
        existing.AssignTask(task.Id);
        _stored.Add(existing);

        var (result, item) = await _sut.SetTaskAsync(Friday, _study.Id, null);

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.Null(item!.Task);
    }

    [Fact]
    public async Task SetTaskAsync_WithNonexistentTask_ReturnsTaskNotFoundAndDoesNotSave()
    {
        var (result, _) = await _sut.SetTaskAsync(Friday, _study.Id, Guid.NewGuid());

        Assert.Equal(ScheduleOperationResult.TaskNotFound, result);
        _occurrenceRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task SetTaskAsync_OnAnActivitiesItem_ReturnsNotAllowedForKind()
    {
        var task = AddTask("P2");

        var (result, _) = await _sut.SetTaskAsync(Friday, _work.Id, task.Id);

        Assert.Equal(ScheduleOperationResult.NotAllowedForKind, result);
    }

    [Fact]
    public async Task SetActivityDoneAsync_WithTheTemplateIdOfAnItemWithoutOccurrence_CreatesItAndMarksTheActivity()
    {
        var template = _work.Activities[1];

        var (result, item) = await _sut.SetActivityDoneAsync(Friday, _work.Id, template.Id, true);

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.Equal([false, true, false], item!.Item.Activities!.Select(a => a.IsDone));
        Assert.NotNull(item.Item.OccurrenceId);
        Assert.NotEqual(template.Id, item.Item.Activities![1].Id);
    }

    [Fact]
    public async Task SetActivityDoneAsync_WithUnknownActivity_ReturnsActivityNotFound()
    {
        var (result, _) = await _sut.SetActivityDoneAsync(Friday, _work.Id, Guid.NewGuid(), true);

        Assert.Equal(ScheduleOperationResult.ActivityNotFound, result);
    }

    [Fact]
    public async Task SetActivityDoneAsync_OnATaskItemExtraActivity_MarksItDone()
    {
        var (_, added) = await _sut.AddActivityAsync(Friday, _study.Id, "Ligar para o banco");
        var extra = added!.Item.Activities[0];

        var (result, item) = await _sut.SetActivityDoneAsync(Friday, _study.Id, extra.Id, true);

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.True(item!.Item.Activities[0].IsDone);
    }

    [Fact]
    public async Task AddActivityAsync_AppendsAnExtraActivityToThatDayOnly()
    {
        var (result, item) = await _sut.AddActivityAsync(Friday, _work.Id, "Revisar PR");

        Assert.Equal(ScheduleOperationResult.Success, result);
        Assert.Equal(4, item!.Item.Activities!.Count);
        Assert.Equal("Revisar PR", item.Item.Activities![3].Title);
        Assert.Equal(3, _work.Activities.Count);
    }

    [Fact]
    public async Task AddActivityAsync_OnATaskItem_AddsAnExtraActivityToThatDayOnly()
    {
        var (result, item) = await _sut.AddActivityAsync(Friday, _study.Id, "Ligar para o banco");

        Assert.Equal(ScheduleOperationResult.Success, result);
        var activity = Assert.Single(item!.Item.Activities);
        Assert.Equal("Ligar para o banco", activity.Title);
        Assert.True(activity.IsExtra);
        Assert.Empty(_study.Activities);
    }

    [Fact]
    public async Task RemoveActivityAsync_RemovesAndSaves()
    {
        var occurrence = Occurrence.ForItem(_work, Friday);
        _stored.Add(occurrence);

        var removed = await _sut.RemoveActivityAsync(occurrence.Id, occurrence.Activities[0].Id);

        Assert.True(removed);
        Assert.Equal(2, occurrence.Activities.Count);
        _occurrenceRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task RemoveActivityAsync_WithUnknownOccurrenceOrActivity_ReturnsFalse()
    {
        var occurrence = Occurrence.ForItem(_work, Friday);
        _stored.Add(occurrence);

        Assert.False(await _sut.RemoveActivityAsync(Guid.NewGuid(), Guid.NewGuid()));
        Assert.False(await _sut.RemoveActivityAsync(occurrence.Id, Guid.NewGuid()));
        _occurrenceRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }
}
