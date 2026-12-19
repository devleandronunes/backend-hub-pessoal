using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Models;
using HubPessoal.Application.Schedule;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Services;

public class ScheduleEditService
{
    private readonly IRoutineRepository _routineRepository;
    private readonly IOccurrenceRepository _occurrenceRepository;
    private readonly IHubTaskRepository _taskRepository;

    public ScheduleEditService(
        IRoutineRepository routineRepository,
        IOccurrenceRepository occurrenceRepository,
        IHubTaskRepository taskRepository)
    {
        _routineRepository = routineRepository;
        _occurrenceRepository = occurrenceRepository;
        _taskRepository = taskRepository;
    }

    public Task<ScheduleEditOutcome> ExecuteAsync(ScheduleEditCommand command, bool dryRun = false) =>
        command.Action switch
        {
            ScheduleEditAction.Create => CreateAsync(command, dryRun),
            ScheduleEditAction.Update => UpdateAsync(command, dryRun),
            ScheduleEditAction.Delete => DeleteAsync(command, dryRun),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

    private async Task<ScheduleEditOutcome> CreateAsync(ScheduleEditCommand command, bool dryRun)
    {
        var routine = await _routineRepository.GetActiveOnAsync(command.Date);
        if (routine is null)
        {
            return Failure(ScheduleEditResult.NoActiveRoutine);
        }

        var kind = command.Kind!.Value;
        var activities = command.Activities ?? [];

        if (command.TaskId is not null)
        {
            if (kind != RoutineItemKind.Task)
            {
                return Failure(ScheduleEditResult.TaskNotAllowedForKind);
            }

            if (await _taskRepository.GetByIdAsync(command.TaskId.Value) is null)
            {
                return Failure(ScheduleEditResult.TaskNotFound);
            }
        }

        if (command.Scope == ScheduleEditScope.OnlyThisDay)
        {
            if (command.DaysOfWeek is { } days && days != DaysOfWeekMask.FromDay(command.Date.DayOfWeek))
            {
                return Failure(ScheduleEditResult.DaysNotEditableForOneDay);
            }

            var oneOff = Occurrence.OneOff(
                command.Date, command.Name!, command.StartTime!.Value, command.EndTime!.Value, kind, activities, command.TaskId);
            await _occurrenceRepository.AddAsync(oneOff);
            return await FinishAsync(OnlyThisDaySummary(routine), dryRun);
        }

        var splits = command.Scope == ScheduleEditScope.FromThisDay && routine.StartDate < command.Date;
        var split = splits ? await SplitAsync(routine, command.Date, command.NewRoutineName) : null;
        var target = split?.Copy ?? routine;

        var item = new RoutineItem(
            target.Id, command.Name!, command.StartTime!.Value, command.EndTime!.Value, command.DaysOfWeek!.Value, kind, activities);
        target.Items.Add(item);

        if (command.TaskId is not null && item.OccursOn(command.Date.DayOfWeek))
        {
            var occurrence = Occurrence.ForItem(item, command.Date);
            occurrence.AssignTask(command.TaskId);
            await _occurrenceRepository.AddAsync(occurrence);
        }

        if (split is null)
        {
            return await FinishAsync(WholeSummary(routine, 0), dryRun);
        }

        await _routineRepository.AddAsync(split.Copy);
        var (repointed, deleted) = await ReassignOccurrencesAsync(command.Date, split.ItemMap, []);
        return await FinishAsync(SplitSummary(routine, split, repointed, deleted), dryRun);
    }

    private async Task<ScheduleEditOutcome> UpdateAsync(ScheduleEditCommand command, bool dryRun)
    {
        var oneOff = await FindOneOffAsync(command);
        if (oneOff is not null)
        {
            return await UpdateOneOffAsync(oneOff, command, dryRun);
        }

        var target = await FindItemAsync(command);
        if (target is null)
        {
            return Failure(ScheduleEditResult.ItemNotFound);
        }

        var (routine, item) = target.Value;

        if (command.Scope == ScheduleEditScope.OnlyThisDay)
        {
            return await UpdateOnlyThisDayAsync(routine, item, command, dryRun);
        }

        var days = command.DaysOfWeek ?? item.DaysOfWeek;
        var kind = command.Kind ?? item.Kind;
        var activities = command.Activities ?? item.ActivityTitles();

        var splits = command.Scope == ScheduleEditScope.FromThisDay && routine.StartDate < command.Date;
        if (!splits)
        {
            item.Update(command.Name!, command.StartTime!.Value, command.EndTime!.Value, days, kind, activities);
            return await FinishAsync(WholeSummary(routine, 0), dryRun);
        }

        var split = await SplitAsync(routine, command.Date, command.NewRoutineName);
        var copiedItem = split.Copy.Items.Single(i => i.Id == split.ItemMap[item.Id]);
        copiedItem.Update(command.Name!, command.StartTime!.Value, command.EndTime!.Value, days, kind, activities);

        await _routineRepository.AddAsync(split.Copy);
        var (repointed, deleted) = await ReassignOccurrencesAsync(command.Date, split.ItemMap, []);
        return await FinishAsync(SplitSummary(routine, split, repointed, deleted), dryRun);
    }

    private async Task<ScheduleEditOutcome> DeleteAsync(ScheduleEditCommand command, bool dryRun)
    {
        var oneOff = await FindOneOffAsync(command);
        if (oneOff is not null)
        {
            if (command.Scope != ScheduleEditScope.OnlyThisDay)
            {
                return Failure(ScheduleEditResult.OneOffRequiresOnlyThisDay);
            }

            _occurrenceRepository.Remove(oneOff);
            return await FinishAsync(new ScheduleEditSummary(
                ScheduleEditScope.OnlyThisDay, false, string.Empty, null, null, null, null, 0, 1), dryRun);
        }

        var target = await FindItemAsync(command);
        if (target is null)
        {
            return Failure(ScheduleEditResult.ItemNotFound);
        }

        var (routine, item) = target.Value;

        if (command.Scope == ScheduleEditScope.OnlyThisDay)
        {
            var occurrence = await _occurrenceRepository.GetByItemAndDateAsync(item.Id, command.Date);
            if (occurrence is { IsCancelled: true })
            {
                return Failure(ScheduleEditResult.ItemNotFound);
            }

            if (occurrence is null)
            {
                occurrence = Occurrence.ForItem(item, command.Date);
                await _occurrenceRepository.AddAsync(occurrence);
            }

            occurrence.Cancel();
            return await FinishAsync(OnlyThisDaySummary(routine), dryRun);
        }

        var splits = command.Scope == ScheduleEditScope.FromThisDay && routine.StartDate < command.Date;
        if (!splits)
        {
            var count = await _occurrenceRepository.CountByItemAsync(item.Id);
            _routineRepository.RemoveItem(item);
            return await FinishAsync(WholeSummary(routine, count), dryRun);
        }

        var split = await SplitAsync(routine, command.Date, command.NewRoutineName);
        var copiedItemId = split.ItemMap[item.Id];
        split.Copy.Items.RemoveAll(i => i.Id == copiedItemId);

        await _routineRepository.AddAsync(split.Copy);
        var (repointed, deleted) = await ReassignOccurrencesAsync(command.Date, split.ItemMap, [item.Id]);
        return await FinishAsync(SplitSummary(routine, split, repointed, deleted), dryRun);
    }

    private async Task<ScheduleEditOutcome> UpdateOnlyThisDayAsync(
        Routine routine, RoutineItem item, ScheduleEditCommand command, bool dryRun)
    {
        if (command.DaysOfWeek is { } days && days != item.DaysOfWeek)
        {
            return Failure(ScheduleEditResult.DaysNotEditableForOneDay);
        }

        if (command.Kind is { } kind && kind != item.Kind)
        {
            return Failure(ScheduleEditResult.KindNotEditableForOneDay);
        }

        if (command.Activities is not null && !command.Activities.SequenceEqual(item.ActivityTitles()))
        {
            return Failure(ScheduleEditResult.ActivitiesNotEditableForOneDay);
        }

        var occurrence = await _occurrenceRepository.GetByItemAndDateAsync(item.Id, command.Date);
        if (occurrence is { IsCancelled: true })
        {
            return Failure(ScheduleEditResult.ItemNotFound);
        }

        if (occurrence is null)
        {
            occurrence = Occurrence.ForItem(item, command.Date);
            await _occurrenceRepository.AddAsync(occurrence);
        }

        occurrence.ApplyOverride(item, command.Name!, command.StartTime!.Value, command.EndTime!.Value);
        return await FinishAsync(OnlyThisDaySummary(routine), dryRun);
    }

    private async Task<ScheduleEditOutcome> UpdateOneOffAsync(
        Occurrence oneOff, ScheduleEditCommand command, bool dryRun)
    {
        if (command.Scope != ScheduleEditScope.OnlyThisDay)
        {
            return Failure(ScheduleEditResult.OneOffRequiresOnlyThisDay);
        }

        if (command.DaysOfWeek is { } days && days != DaysOfWeekMask.FromDay(command.Date.DayOfWeek))
        {
            return Failure(ScheduleEditResult.DaysNotEditableForOneDay);
        }

        if (command.Kind is { } kind && kind != oneOff.Kind)
        {
            return Failure(ScheduleEditResult.KindNotEditableForOneDay);
        }

        if (command.Activities is not null)
        {
            return Failure(ScheduleEditResult.ActivitiesNotEditableForOneDay);
        }

        oneOff.EditOneOff(command.Name!, command.StartTime!.Value, command.EndTime!.Value);
        return await FinishAsync(new ScheduleEditSummary(
            ScheduleEditScope.OnlyThisDay, false, string.Empty, null, null, null, null, 0, 0), dryRun);
    }

    private async Task<Occurrence?> FindOneOffAsync(ScheduleEditCommand command)
    {
        var occurrence = await _occurrenceRepository.GetByIdAsync(command.ItemId!.Value);
        return occurrence is { RoutineItemId: null, IsCancelled: false } && occurrence.Date == command.Date
            ? occurrence
            : null;
    }

    private async Task<(Routine Routine, RoutineItem Item)?> FindItemAsync(ScheduleEditCommand command)
    {
        var routine = await _routineRepository.GetActiveOnAsync(command.Date);
        var item = routine?.Items.FirstOrDefault(i => i.Id == command.ItemId && i.OccursOn(command.Date.DayOfWeek));
        return routine is null || item is null ? null : (routine, item);
    }

    private async Task<RoutineSplit> SplitAsync(Routine routine, DateOnly date, string? newRoutineName)
    {
        var name = string.IsNullOrWhiteSpace(newRoutineName)
            ? RoutineNaming.NextName(routine.Name, await _routineRepository.GetNamesAsync())
            : newRoutineName;

        var itemMap = new Dictionary<Guid, Guid>();
        var copy = routine.Duplicate(name, date, routine.EndDate, itemMap);
        routine.EndOn(date.AddDays(-1));
        return new RoutineSplit(copy, itemMap);
    }

    private async Task<(int Repointed, int Deleted)> ReassignOccurrencesAsync(
        DateOnly from, Dictionary<Guid, Guid> itemMap, ICollection<Guid> removedItemIds)
    {
        var occurrences = await _occurrenceRepository.GetFromDateForItemsAsync(itemMap.Keys.ToList(), from);
        var repointed = 0;
        var deleted = 0;

        foreach (var occurrence in occurrences)
        {
            var oldItemId = occurrence.RoutineItemId!.Value;
            if (removedItemIds.Contains(oldItemId))
            {
                _occurrenceRepository.Remove(occurrence);
                deleted++;
            }
            else
            {
                occurrence.ReassignTo(itemMap[oldItemId]);
                repointed++;
            }
        }

        return (repointed, deleted);
    }

    private async Task<ScheduleEditOutcome> FinishAsync(ScheduleEditSummary summary, bool dryRun)
    {
        if (!dryRun)
        {
            await _routineRepository.SaveChangesAsync();
        }

        return new ScheduleEditOutcome(ScheduleEditResult.Success, summary);
    }

    private static ScheduleEditOutcome Failure(ScheduleEditResult result) => new(result, null);

    private static ScheduleEditSummary OnlyThisDaySummary(Routine routine) =>
        new(ScheduleEditScope.OnlyThisDay, false, routine.Name, null, null, null, null, 0, 0);

    private static ScheduleEditSummary WholeSummary(Routine routine, int deleted) =>
        new(ScheduleEditScope.WholeRoutine, false, routine.Name, null, null, null, null, 0, deleted);

    private static ScheduleEditSummary SplitSummary(Routine routine, RoutineSplit split, int repointed, int deleted) =>
        new(
            ScheduleEditScope.FromThisDay,
            true,
            routine.Name,
            routine.EndDate,
            split.Copy.Name,
            split.Copy.StartDate,
            split.Copy.EndDate,
            repointed,
            deleted);

    private sealed record RoutineSplit(Routine Copy, Dictionary<Guid, Guid> ItemMap);
}
