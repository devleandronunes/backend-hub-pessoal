using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Models;
using HubPessoal.Application.Services;
using HubPessoal.Domain.Entities;
using Moq;

namespace HubPessoal.UnitTests.Services;

public class ScheduleEditServiceTests
{
    private static readonly DateOnly Dec14 = new(2026, 12, 14);
    private static readonly DateOnly Dec15 = new(2026, 12, 15);
    private static readonly DateOnly Dec18 = new(2026, 12, 18);
    private static readonly DateOnly Dec19 = new(2026, 12, 19);
    private static readonly DateOnly Dec22 = new(2026, 12, 22);
    private static readonly DateOnly Dec23 = new(2026, 12, 23);
    private static readonly DateOnly Dec24 = new(2026, 12, 24);
    private static readonly DateOnly Dec25 = new(2026, 12, 25);
    private static readonly DateOnly Dec31 = new(2026, 12, 31);
    private static readonly DateOnly Jan1 = new(2027, 1, 1);

    private readonly Mock<IRoutineRepository> _routineRepository = new();
    private readonly Mock<IOccurrenceRepository> _occurrenceRepository = new();
    private readonly Mock<IHubTaskRepository> _taskRepository = new();
    private readonly List<Routine> _routines = [];
    private readonly List<Routine> _added = [];
    private readonly List<Occurrence> _stored = [];
    private readonly List<Occurrence> _removed = [];
    private readonly List<HubTask> _tasks = [];
    private readonly Routine _routineA;
    private readonly RoutineItem _study;
    private readonly RoutineItem _work;
    private readonly ScheduleEditService _sut;

    public ScheduleEditServiceTests()
    {
        _routineA = new Routine("Rotina A", Dec14, null);
        _study = new RoutineItem(
            _routineA.Id, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0),
            DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
        _work = new RoutineItem(
            _routineA.Id, "Trabalhar", new TimeOnly(10, 0), new TimeOnly(18, 0),
            DaysOfWeekMask.Weekdays, RoutineItemKind.Activities, ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"]);
        _routineA.Items.AddRange([_study, _work]);
        _routines.Add(_routineA);

        _routineRepository.Setup(r => r.GetActiveOnAsync(It.IsAny<DateOnly>()))
            .ReturnsAsync((DateOnly date) => _routines.FirstOrDefault(r => r.Contains(date)));
        _routineRepository.Setup(r => r.GetNamesAsync())
            .ReturnsAsync(() => _routines.Concat(_added).Select(r => r.Name).ToList());
        _routineRepository.Setup(r => r.AddAsync(It.IsAny<Routine>()))
            .Callback((Routine routine) => _added.Add(routine))
            .Returns(Task.CompletedTask);

        _occurrenceRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid id) => _stored.FirstOrDefault(o => o.Id == id));
        _occurrenceRepository.Setup(r => r.GetByItemAndDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>()))
            .ReturnsAsync((Guid itemId, DateOnly date) => _stored.FirstOrDefault(o => o.RoutineItemId == itemId && o.Date == date));
        _occurrenceRepository.Setup(r => r.GetFromDateForItemsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<DateOnly>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, DateOnly from) => _stored
                .Where(o => o.RoutineItemId is not null && ids.Contains(o.RoutineItemId.Value) && o.Date >= from)
                .ToList());
        _occurrenceRepository.Setup(r => r.CountByItemAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid itemId) => _stored.Count(o => o.RoutineItemId == itemId));
        _occurrenceRepository.Setup(r => r.AddAsync(It.IsAny<Occurrence>()))
            .Callback((Occurrence occurrence) => _stored.Add(occurrence))
            .Returns(Task.CompletedTask);
        _occurrenceRepository.Setup(r => r.Remove(It.IsAny<Occurrence>()))
            .Callback((Occurrence occurrence) =>
            {
                _stored.Remove(occurrence);
                _removed.Add(occurrence);
            });

        _taskRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>()))
            .ReturnsAsync((Guid id) => _tasks.FirstOrDefault(t => t.Id == id));

        _sut = new ScheduleEditService(_routineRepository.Object, _occurrenceRepository.Object, _taskRepository.Object);
    }

    private Occurrence StoreOccurrence(RoutineItem item, DateOnly date, HubTaskStatus status = HubTaskStatus.Todo)
    {
        var occurrence = Occurrence.ForItem(item, date);
        occurrence.ChangeStatus(status);
        _stored.Add(occurrence);
        return occurrence;
    }

    private static ScheduleEditCommand Update(
        ScheduleEditScope scope,
        DateOnly date,
        Guid itemId,
        string name = "Estudar C#",
        TimeOnly? start = null,
        TimeOnly? end = null,
        int? days = null,
        RoutineItemKind? kind = null,
        IReadOnlyList<string>? activities = null,
        string? newRoutineName = null) =>
        new(
            ScheduleEditAction.Update, date, scope, itemId, name,
            start ?? new TimeOnly(8, 0), end ?? new TimeOnly(9, 0), days, kind, activities, null, newRoutineName);

    private static ScheduleEditCommand Delete(
        ScheduleEditScope scope, DateOnly date, Guid itemId, string? newRoutineName = null) =>
        new(ScheduleEditAction.Delete, date, scope, itemId, null, null, null, null, null, null, null, newRoutineName);

    private static ScheduleEditCommand Create(
        ScheduleEditScope scope,
        DateOnly date,
        string name = "Revisão semanal",
        int? days = null,
        RoutineItemKind kind = RoutineItemKind.Task,
        IReadOnlyList<string>? activities = null,
        Guid? taskId = null,
        string? newRoutineName = null) =>
        new(
            ScheduleEditAction.Create, date, scope, null, name,
            new TimeOnly(16, 0), new TimeOnly(17, 0), days ?? DaysOfWeekMask.FromDay(date.DayOfWeek), kind, activities, taskId, newRoutineName);

    [Fact]
    public async Task Update_FromThisDay_SplitsTheRoutineAndEditsOnlyTheCopy()
    {
        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Equal(Dec23, _routineA.EndDate);
        var copy = Assert.Single(_added);
        Assert.Equal("Rotina B", copy.Name);
        Assert.Equal(Dec24, copy.StartDate);
        Assert.Null(copy.EndDate);
        Assert.Equal(2, copy.Items.Count);
        var copiedStudy = copy.Items.Single(i => i.Name == "Estudar C#");
        Assert.Equal(new TimeOnly(8, 0), copiedStudy.StartTime);
        Assert.Equal(new TimeOnly(9, 0), copiedStudy.EndTime);
        Assert.Equal(new TimeOnly(9, 0), _study.StartTime);
        Assert.Equal(new TimeOnly(10, 0), _study.EndTime);
        var copiedWork = copy.Items.Single(i => i.Name == "Trabalhar");
        Assert.Equal(new TimeOnly(10, 0), copiedWork.StartTime);
        Assert.Equal(["Ler e-mail", "Fazer treinamento", "Preencher timesheet"], copiedWork.ActivityTitles());
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task Update_FromThisDay_ReportsTheSplitInTheSummary()
    {
        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        var summary = outcome.Summary!;
        Assert.Equal(ScheduleEditScope.FromThisDay, summary.EffectiveScope);
        Assert.True(summary.SplitsRoutine);
        Assert.Equal("Rotina A", summary.RoutineName);
        Assert.Equal(Dec23, summary.RoutineNewEndDate);
        Assert.Equal("Rotina B", summary.NewRoutineName);
        Assert.Equal(Dec24, summary.NewRoutineStartDate);
        Assert.Null(summary.NewRoutineEndDate);
    }

    [Fact]
    public async Task Update_FromThisDay_OnTheRoutineStartDate_DoesNotSplit()
    {
        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec14, _study.Id));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Equal(ScheduleEditScope.WholeRoutine, outcome.Summary!.EffectiveScope);
        Assert.False(outcome.Summary.SplitsRoutine);
        Assert.Empty(_added);
        Assert.Null(_routineA.EndDate);
        Assert.Equal(new TimeOnly(8, 0), _study.StartTime);
        _routineRepository.Verify(r => r.AddAsync(It.IsAny<Routine>()), Times.Never);
    }

    [Fact]
    public async Task Update_FromThisDay_OnTheDayAfterTheStart_SplitsLeavingASingleDayBehind()
    {
        await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec15, _study.Id));

        Assert.Equal(Dec14, _routineA.EndDate);
        Assert.Equal(Dec15, Assert.Single(_added).StartDate);
    }

    [Fact]
    public async Task Update_FromThisDay_InheritsTheEndDateOfTheCurrentRoutine()
    {
        _routineA.Update("Rotina A", Dec14, Dec31);

        await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        Assert.Equal(Dec23, _routineA.EndDate);
        Assert.Equal(Dec31, Assert.Single(_added).EndDate);
    }

    [Fact]
    public async Task Update_FromThisDay_WithARoutineScheduledAhead_LeavesItUntouched()
    {
        _routineA.Update("Rotina A", Dec14, Dec31);
        var routineB = new Routine("Rotina B", Jan1, null);
        var studyB = new RoutineItem(
            routineB.Id, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
        routineB.Items.Add(studyB);
        _routines.Add(routineB);
        var occurrenceB = StoreOccurrence(studyB, new DateOnly(2027, 1, 4), HubTaskStatus.Done);

        await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec22, _study.Id));

        var copy = Assert.Single(_added);
        Assert.Equal("Rotina C", copy.Name);
        Assert.Equal(Dec31, copy.EndDate);
        Assert.Equal(Jan1, routineB.StartDate);
        Assert.Null(routineB.EndDate);
        Assert.Equal(studyB.Id, occurrenceB.RoutineItemId);
        Assert.Equal(new TimeOnly(9, 0), studyB.StartTime);
    }

    [Fact]
    public async Task Update_FromThisDay_RepointsOccurrencesFromTheDateOnAndKeepsTheEarlierOnes()
    {
        var task = new HubTask("P2", string.Empty, null);
        var before = StoreOccurrence(_study, Dec22, HubTaskStatus.Done);
        var onDate = StoreOccurrence(_study, Dec24, HubTaskStatus.InProgress);
        onDate.AssignTask(task.Id);
        var after = StoreOccurrence(_study, Dec25);
        var workAfter = StoreOccurrence(_work, Dec25);

        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        var copy = Assert.Single(_added);
        var copiedStudy = copy.Items.Single(i => i.Name == "Estudar C#");
        var copiedWork = copy.Items.Single(i => i.Name == "Trabalhar");
        Assert.Equal(_study.Id, before.RoutineItemId);
        Assert.Equal(copiedStudy.Id, onDate.RoutineItemId);
        Assert.Equal(copiedStudy.Id, after.RoutineItemId);
        Assert.Equal(copiedWork.Id, workAfter.RoutineItemId);
        Assert.Equal(3, outcome.Summary!.OccurrencesRepointed);
        Assert.Equal(0, outcome.Summary.OccurrencesDeleted);
    }

    [Fact]
    public async Task Update_FromThisDay_PreservesStatusAndTaskOfTheRepointedOccurrences()
    {
        var task = new HubTask("P2", string.Empty, null);
        var occurrence = StoreOccurrence(_study, Dec24, HubTaskStatus.Done);
        occurrence.AssignTask(task.Id);

        await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        Assert.Equal(HubTaskStatus.Done, occurrence.Status);
        Assert.Equal(task.Id, occurrence.TaskId);
    }

    [Fact]
    public async Task Update_FromThisDay_DoesNotTouchOneOffOccurrences()
    {
        var oneOff = Occurrence.OneOff(Dec24, "Ceia", new TimeOnly(20, 0), new TimeOnly(22, 0), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        Assert.Null(oneOff.RoutineItemId);
        Assert.Equal(0, outcome.Summary!.OccurrencesRepointed);
    }

    [Fact]
    public async Task Update_FromThisDay_UsesTheRequestedNameForTheNewRoutine()
    {
        await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id, newRoutineName: "Rotina de janeiro"));

        Assert.Equal("Rotina de janeiro", Assert.Single(_added).Name);
    }

    [Fact]
    public async Task Update_FromThisDay_WhenRoutineBAlreadyExists_NamesTheNewOneRotinaC()
    {
        _routineA.Update("Rotina A", Dec14, Dec31);
        _routines.Add(new Routine("Rotina B", Jan1, null));

        await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        Assert.Equal("Rotina C", Assert.Single(_added).Name);
    }

    [Fact]
    public async Task Update_FromThisDay_KeepsTheDaysKindAndActivitiesWhenNotSent()
    {
        await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _work.Id, name: "Trabalhar"));

        var copiedWork = Assert.Single(_added).Items.Single(i => i.Name == "Trabalhar");
        Assert.Equal(DaysOfWeekMask.Weekdays, copiedWork.DaysOfWeek);
        Assert.Equal(RoutineItemKind.Activities, copiedWork.Kind);
        Assert.Equal(["Ler e-mail", "Fazer treinamento", "Preencher timesheet"], copiedWork.ActivityTitles());
    }

    [Fact]
    public async Task Update_FromThisDay_AppliesNewDaysKindAndActivitiesToTheCopyOnly()
    {
        await _sut.ExecuteAsync(Update(
            ScheduleEditScope.FromThisDay, Dec24, _work.Id,
            name: "Trabalhar", days: DaysOfWeekMask.FromDays([DayOfWeek.Monday, DayOfWeek.Thursday]),
            kind: RoutineItemKind.Activities, activities: ["Reunião"]));

        var copiedWork = Assert.Single(_added).Items.Single(i => i.Name == "Trabalhar");
        Assert.Equal(9, copiedWork.DaysOfWeek);
        Assert.Equal(["Reunião"], copiedWork.ActivityTitles());
        Assert.Equal(DaysOfWeekMask.Weekdays, _work.DaysOfWeek);
        Assert.Equal(3, _work.Activities.Count);
    }

    [Fact]
    public async Task Update_FromThisDay_AsDryRun_DoesNotSaveButReportsTheCounts()
    {
        StoreOccurrence(_study, Dec24);
        StoreOccurrence(_study, Dec25);

        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.FromThisDay, Dec24, _study.Id), dryRun: true);

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.True(outcome.Summary!.SplitsRoutine);
        Assert.Equal(2, outcome.Summary.OccurrencesRepointed);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Update_OnADayTheItemDoesNotOccur_ReturnsItemNotFound()
    {
        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.WholeRoutine, Dec19, _study.Id));

        Assert.Equal(ScheduleEditResult.ItemNotFound, outcome.Result);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Update_OnADateWithoutRoutine_ReturnsItemNotFound()
    {
        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.WholeRoutine, new DateOnly(2026, 12, 7), _study.Id));

        Assert.Equal(ScheduleEditResult.ItemNotFound, outcome.Result);
    }

    [Fact]
    public async Task Update_WholeRoutine_ChangesTheItemInPlace()
    {
        var outcome = await _sut.ExecuteAsync(Update(
            ScheduleEditScope.WholeRoutine, Dec24, _study.Id, name: "Estudar EF Core", days: DaysOfWeekMask.FromDay(DayOfWeek.Monday)));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Equal("Estudar EF Core", _study.Name);
        Assert.Equal(new TimeOnly(8, 0), _study.StartTime);
        Assert.Equal(1, _study.DaysOfWeek);
        Assert.Empty(_added);
        Assert.Null(_routineA.EndDate);
        _occurrenceRepository.Verify(r => r.GetFromDateForItemsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<DateOnly>()), Times.Never);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task Update_WholeRoutine_KeepsTheActivitiesWhenNotSent()
    {
        await _sut.ExecuteAsync(Update(ScheduleEditScope.WholeRoutine, Dec24, _work.Id, name: "Trabalhar"));

        Assert.Equal(3, _work.Activities.Count);
    }

    [Fact]
    public async Task Update_OnlyThisDay_CreatesAnOccurrenceWithJustTheDifferences()
    {
        var outcome = await _sut.ExecuteAsync(Update(
            ScheduleEditScope.OnlyThisDay, Dec18, _study.Id, name: "Estudar C#", start: new TimeOnly(8, 0), end: new TimeOnly(10, 0)));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        var occurrence = Assert.Single(_stored);
        Assert.Equal(Dec18, occurrence.Date);
        Assert.Null(occurrence.Name);
        Assert.Equal(new TimeOnly(8, 0), occurrence.StartTime);
        Assert.Null(occurrence.EndTime);
        Assert.Equal(new TimeOnly(9, 0), _study.StartTime);
        Assert.Empty(_added);
        Assert.Null(_routineA.EndDate);
    }

    [Fact]
    public async Task Update_OnlyThisDay_ReusesTheExistingOccurrence()
    {
        var existing = StoreOccurrence(_study, Dec18, HubTaskStatus.Done);

        await _sut.ExecuteAsync(Update(ScheduleEditScope.OnlyThisDay, Dec18, _study.Id, name: "Estudar EF Core"));

        Assert.Single(_stored);
        Assert.Equal("Estudar EF Core", existing.Name);
        Assert.Equal(HubTaskStatus.Done, existing.Status);
    }

    [Fact]
    public async Task Update_OnlyThisDay_DoesNotTouchOtherDays()
    {
        var thursday = StoreOccurrence(_study, new DateOnly(2026, 12, 17));

        await _sut.ExecuteAsync(Update(ScheduleEditScope.OnlyThisDay, Dec18, _study.Id));

        Assert.Null(thursday.StartTime);
        Assert.Equal(2, _stored.Count);
    }

    [Fact]
    public async Task Update_OnlyThisDay_WithDifferentDays_ReturnsDaysNotEditable()
    {
        var outcome = await _sut.ExecuteAsync(Update(
            ScheduleEditScope.OnlyThisDay, Dec18, _study.Id, days: DaysOfWeekMask.FromDay(DayOfWeek.Monday)));

        Assert.Equal(ScheduleEditResult.DaysNotEditableForOneDay, outcome.Result);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
        Assert.Empty(_stored);
    }

    [Fact]
    public async Task Update_OnlyThisDay_WithTheSameDays_Succeeds()
    {
        var outcome = await _sut.ExecuteAsync(Update(
            ScheduleEditScope.OnlyThisDay, Dec18, _study.Id, days: DaysOfWeekMask.Weekdays, kind: RoutineItemKind.Task));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
    }

    [Fact]
    public async Task Update_OnlyThisDay_WithDifferentKind_ReturnsKindNotEditable()
    {
        var outcome = await _sut.ExecuteAsync(Update(
            ScheduleEditScope.OnlyThisDay, Dec18, _study.Id, kind: RoutineItemKind.Activities));

        Assert.Equal(ScheduleEditResult.KindNotEditableForOneDay, outcome.Result);
    }

    [Fact]
    public async Task Update_OnlyThisDay_WithDifferentActivities_ReturnsActivitiesNotEditable()
    {
        var outcome = await _sut.ExecuteAsync(Update(
            ScheduleEditScope.OnlyThisDay, Dec18, _work.Id, name: "Trabalhar", activities: ["Outra"]));

        Assert.Equal(ScheduleEditResult.ActivitiesNotEditableForOneDay, outcome.Result);
    }

    [Fact]
    public async Task Update_OnlyThisDay_OnACancelledOccurrence_ReturnsItemNotFound()
    {
        var cancelled = StoreOccurrence(_study, Dec18);
        cancelled.Cancel();

        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.OnlyThisDay, Dec18, _study.Id));

        Assert.Equal(ScheduleEditResult.ItemNotFound, outcome.Result);
    }

    [Fact]
    public async Task Update_OfAOneOff_ChangesItsOwnData()
    {
        var oneOff = Occurrence.OneOff(Dec18, "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var outcome = await _sut.ExecuteAsync(Update(
            ScheduleEditScope.OnlyThisDay, Dec18, oneOff.Id, name: "Dentista (retorno)", start: new TimeOnly(9, 0), end: new TimeOnly(10, 0)));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Equal("Dentista (retorno)", oneOff.Name);
        Assert.Equal(new TimeOnly(9, 0), oneOff.StartTime);
        Assert.Equal(new TimeOnly(10, 0), oneOff.EndTime);
    }

    [Theory]
    [InlineData(ScheduleEditScope.WholeRoutine)]
    [InlineData(ScheduleEditScope.FromThisDay)]
    public async Task Update_OfAOneOff_WithAnotherScope_ReturnsOneOffRequiresOnlyThisDay(ScheduleEditScope scope)
    {
        var oneOff = Occurrence.OneOff(Dec18, "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var outcome = await _sut.ExecuteAsync(Update(scope, Dec18, oneOff.Id));

        Assert.Equal(ScheduleEditResult.OneOffRequiresOnlyThisDay, outcome.Result);
        Assert.Empty(_added);
    }

    [Fact]
    public async Task Update_OfAOneOffOnAnotherDate_ReturnsItemNotFound()
    {
        var oneOff = Occurrence.OneOff(Dec18, "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var outcome = await _sut.ExecuteAsync(Update(ScheduleEditScope.OnlyThisDay, Dec15, oneOff.Id));

        Assert.Equal(ScheduleEditResult.ItemNotFound, outcome.Result);
    }

    [Fact]
    public async Task Delete_OnlyThisDay_CancelsTheOccurrenceCreatingItWhenNeeded()
    {
        var outcome = await _sut.ExecuteAsync(Delete(ScheduleEditScope.OnlyThisDay, Dec18, _study.Id));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.True(Assert.Single(_stored).IsCancelled);
        Assert.Contains(_study, _routineA.Items);
        _routineRepository.Verify(r => r.RemoveItem(It.IsAny<RoutineItem>()), Times.Never);
    }

    [Fact]
    public async Task Delete_OnlyThisDay_KeepsTheStatusOfAnExistingOccurrence()
    {
        var existing = StoreOccurrence(_study, Dec18, HubTaskStatus.Done);

        await _sut.ExecuteAsync(Delete(ScheduleEditScope.OnlyThisDay, Dec18, _study.Id));

        Assert.True(existing.IsCancelled);
        Assert.Equal(HubTaskStatus.Done, existing.Status);
    }

    [Fact]
    public async Task Delete_OnlyThisDay_Twice_ReturnsItemNotFound()
    {
        await _sut.ExecuteAsync(Delete(ScheduleEditScope.OnlyThisDay, Dec18, _study.Id));

        var outcome = await _sut.ExecuteAsync(Delete(ScheduleEditScope.OnlyThisDay, Dec18, _study.Id));

        Assert.Equal(ScheduleEditResult.ItemNotFound, outcome.Result);
    }

    [Fact]
    public async Task Delete_OfAOneOff_RemovesTheOccurrence()
    {
        var oneOff = Occurrence.OneOff(Dec18, "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var outcome = await _sut.ExecuteAsync(Delete(ScheduleEditScope.OnlyThisDay, Dec18, oneOff.Id));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Contains(oneOff, _removed);
    }

    [Fact]
    public async Task Delete_OfAOneOff_WithAnotherScope_ReturnsOneOffRequiresOnlyThisDay()
    {
        var oneOff = Occurrence.OneOff(Dec18, "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        _stored.Add(oneOff);

        var outcome = await _sut.ExecuteAsync(Delete(ScheduleEditScope.WholeRoutine, Dec18, oneOff.Id));

        Assert.Equal(ScheduleEditResult.OneOffRequiresOnlyThisDay, outcome.Result);
        Assert.Empty(_removed);
    }

    [Fact]
    public async Task Delete_WholeRoutine_RemovesTheItemAndReportsTheOccurrencesItWillTake()
    {
        StoreOccurrence(_study, Dec22);
        StoreOccurrence(_study, Dec24);
        StoreOccurrence(_work, Dec24);

        var outcome = await _sut.ExecuteAsync(Delete(ScheduleEditScope.WholeRoutine, Dec24, _study.Id));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Equal(2, outcome.Summary!.OccurrencesDeleted);
        _routineRepository.Verify(r => r.RemoveItem(_study), Times.Once);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task Delete_FromThisDay_LeavesTheItemOutOfTheCopyAndDeletesTheFutureOccurrences()
    {
        var before = StoreOccurrence(_study, Dec22, HubTaskStatus.Done);
        var onDate = StoreOccurrence(_study, Dec24);
        var after = StoreOccurrence(_study, Dec25);
        var workAfter = StoreOccurrence(_work, Dec25);

        var outcome = await _sut.ExecuteAsync(Delete(ScheduleEditScope.FromThisDay, Dec24, _study.Id));

        var copy = Assert.Single(_added);
        Assert.Equal(["Trabalhar"], copy.Items.Select(i => i.Name));
        Assert.Contains(_study, _routineA.Items);
        Assert.Equal(Dec23, _routineA.EndDate);
        Assert.Contains(before, _stored);
        Assert.Equal(_study.Id, before.RoutineItemId);
        Assert.Contains(onDate, _removed);
        Assert.Contains(after, _removed);
        Assert.Equal(copy.Items[0].Id, workAfter.RoutineItemId);
        Assert.Equal(2, outcome.Summary!.OccurrencesDeleted);
        Assert.Equal(1, outcome.Summary.OccurrencesRepointed);
    }

    [Fact]
    public async Task Delete_FromThisDay_OnTheRoutineStartDate_RemovesTheItemWithoutSplitting()
    {
        var outcome = await _sut.ExecuteAsync(Delete(ScheduleEditScope.FromThisDay, Dec14, _study.Id));

        Assert.Equal(ScheduleEditScope.WholeRoutine, outcome.Summary!.EffectiveScope);
        Assert.Empty(_added);
        _routineRepository.Verify(r => r.RemoveItem(_study), Times.Once);
    }

    [Fact]
    public async Task Create_OnlyThisDay_CreatesAOneOffOccurrence()
    {
        var outcome = await _sut.ExecuteAsync(Create(ScheduleEditScope.OnlyThisDay, Dec18, name: "Dentista"));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        var oneOff = Assert.Single(_stored);
        Assert.Null(oneOff.RoutineItemId);
        Assert.Equal("Dentista", oneOff.Name);
        Assert.Equal(Dec18, oneOff.Date);
        Assert.Equal(2, _routineA.Items.Count);
        Assert.Empty(_added);
    }

    [Fact]
    public async Task Create_OnlyThisDay_WithATask_AssignsItToTheOneOff()
    {
        var task = new HubTask("P2", string.Empty, null);
        _tasks.Add(task);

        await _sut.ExecuteAsync(Create(ScheduleEditScope.OnlyThisDay, Dec18, taskId: task.Id));

        Assert.Equal(task.Id, Assert.Single(_stored).TaskId);
    }

    [Fact]
    public async Task Create_OnlyThisDay_WithDaysOtherThanTheDate_ReturnsDaysNotEditable()
    {
        var outcome = await _sut.ExecuteAsync(Create(ScheduleEditScope.OnlyThisDay, Dec18, days: DaysOfWeekMask.Weekdays));

        Assert.Equal(ScheduleEditResult.DaysNotEditableForOneDay, outcome.Result);
    }

    [Fact]
    public async Task Create_WithoutActiveRoutine_ReturnsNoActiveRoutine()
    {
        var outcome = await _sut.ExecuteAsync(Create(ScheduleEditScope.WholeRoutine, new DateOnly(2026, 12, 7)));

        Assert.Equal(ScheduleEditResult.NoActiveRoutine, outcome.Result);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Create_WithNonexistentTask_ReturnsTaskNotFound()
    {
        var outcome = await _sut.ExecuteAsync(Create(ScheduleEditScope.WholeRoutine, Dec19, taskId: Guid.NewGuid()));

        Assert.Equal(ScheduleEditResult.TaskNotFound, outcome.Result);
    }

    [Fact]
    public async Task Create_WithATaskOnAnActivitiesItem_ReturnsTaskNotAllowedForKind()
    {
        var outcome = await _sut.ExecuteAsync(Create(
            ScheduleEditScope.WholeRoutine, Dec19, kind: RoutineItemKind.Activities, activities: ["Caixas"], taskId: Guid.NewGuid()));

        Assert.Equal(ScheduleEditResult.TaskNotAllowedForKind, outcome.Result);
    }

    [Fact]
    public async Task Create_WholeRoutine_AddsTheItemToTheCurrentRoutine()
    {
        var outcome = await _sut.ExecuteAsync(Create(
            ScheduleEditScope.WholeRoutine, Dec19, days: DaysOfWeekMask.FromDays([DayOfWeek.Saturday, DayOfWeek.Sunday])));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Equal(3, _routineA.Items.Count);
        var created = _routineA.Items.Single(i => i.Name == "Revisão semanal");
        Assert.Equal(_routineA.Id, created.RoutineId);
        Assert.Equal(96, created.DaysOfWeek);
        Assert.Empty(_added);
        Assert.Null(_routineA.EndDate);
    }

    [Fact]
    public async Task Create_WholeRoutine_WithATask_CreatesTheOccurrenceOfThatDay()
    {
        var task = new HubTask("P2", string.Empty, null);
        _tasks.Add(task);

        await _sut.ExecuteAsync(Create(ScheduleEditScope.WholeRoutine, Dec19, taskId: task.Id));

        var occurrence = Assert.Single(_stored);
        Assert.Equal(task.Id, occurrence.TaskId);
        Assert.Equal(Dec19, occurrence.Date);
        Assert.Equal(_routineA.Items.Single(i => i.Name == "Revisão semanal").Id, occurrence.RoutineItemId);
    }

    [Fact]
    public async Task Create_WholeRoutine_WithATaskOnADayTheItemDoesNotOccur_DoesNotCreateAnOccurrence()
    {
        var task = new HubTask("P2", string.Empty, null);
        _tasks.Add(task);

        await _sut.ExecuteAsync(Create(
            ScheduleEditScope.WholeRoutine, Dec19, days: DaysOfWeekMask.FromDay(DayOfWeek.Monday), taskId: task.Id));

        Assert.Empty(_stored);
    }

    [Fact]
    public async Task Create_FromThisDay_AddsTheItemOnlyToTheNewRoutine()
    {
        var outcome = await _sut.ExecuteAsync(Create(ScheduleEditScope.FromThisDay, Dec24, days: DaysOfWeekMask.Weekdays));

        Assert.Equal(ScheduleEditResult.Success, outcome.Result);
        Assert.Equal(2, _routineA.Items.Count);
        var copy = Assert.Single(_added);
        Assert.Equal(3, copy.Items.Count);
        Assert.Contains(copy.Items, i => i.Name == "Revisão semanal");
        Assert.Equal(Dec23, _routineA.EndDate);
    }

    [Fact]
    public async Task Create_FromThisDay_OnTheRoutineStartDate_AddsTheItemToTheRoutineItself()
    {
        var outcome = await _sut.ExecuteAsync(Create(ScheduleEditScope.FromThisDay, Dec14, days: DaysOfWeekMask.Weekdays));

        Assert.Equal(ScheduleEditScope.WholeRoutine, outcome.Summary!.EffectiveScope);
        Assert.Equal(3, _routineA.Items.Count);
        Assert.Empty(_added);
    }

    [Fact]
    public async Task Create_FromThisDay_RepointsTheFutureOccurrencesOfTheOtherItems()
    {
        var future = StoreOccurrence(_study, Dec25);

        await _sut.ExecuteAsync(Create(ScheduleEditScope.FromThisDay, Dec24, days: DaysOfWeekMask.Weekdays));

        var copiedStudy = Assert.Single(_added).Items.Single(i => i.Name == "Estudar C#");
        Assert.Equal(copiedStudy.Id, future.RoutineItemId);
    }
}
