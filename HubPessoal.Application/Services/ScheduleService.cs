using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Schedule;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Services;

public enum ScheduleOperationResult { Success, ItemNotFound, ActivityNotFound, TaskNotFound, NotAllowedForKind }

public record ScheduleItemView(ResolvedItem Item, HubTask? Task, HubTask? SuggestedTask);

public record ScheduleDayView(DateOnly Date, Routine? Routine, IReadOnlyList<ScheduleItemView> Items);

public class ScheduleService
{
    public const int MaxWindowDays = 31;

    private readonly IRoutineRepository _routineRepository;
    private readonly IOccurrenceRepository _occurrenceRepository;
    private readonly IHubTaskRepository _taskRepository;

    public ScheduleService(
        IRoutineRepository routineRepository,
        IOccurrenceRepository occurrenceRepository,
        IHubTaskRepository taskRepository)
    {
        _routineRepository = routineRepository;
        _occurrenceRepository = occurrenceRepository;
        _taskRepository = taskRepository;
    }

    public static bool IsValidWindow(DateOnly from, DateOnly to) =>
        from <= to && to.DayNumber - from.DayNumber + 1 <= MaxWindowDays;

    public async Task<List<ScheduleDayView>> GetWindowAsync(DateOnly from, DateOnly to)
    {
        var routines = await _routineRepository.GetOverlappingAsync(from, to);
        var occurrences = await _occurrenceRepository.GetByDateRangeAsync(from, to);

        var days = new List<ResolvedDay>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            days.Add(ScheduleResolver.ResolveDay(date, routines.FirstOrDefault(r => r.Contains(date)), occurrences));
        }

        var suggestions = await BuildSuggestionsAsync(from, routines, occurrences, days);

        var taskIds = days
            .SelectMany(d => d.Items)
            .Where(i => i.TaskId is not null)
            .Select(i => i.TaskId!.Value)
            .Concat(suggestions.Values)
            .Distinct()
            .ToList();
        var tasks = (await _taskRepository.GetByIdsAsync(taskIds)).ToDictionary(t => t.Id);

        return days
            .Select(day => new ScheduleDayView(
                day.Date,
                day.Routine,
                day.Items.Select(item => ToView(day.Date, item, tasks, suggestions)).ToList()))
            .ToList();
    }

    public async Task<(ScheduleOperationResult Result, ScheduleItemView? Item)> ChangeStatusAsync(
        DateOnly date, Guid itemId, HubTaskStatus status)
    {
        var target = await FindOrCreateOccurrenceAsync(date, itemId);
        if (target is null)
        {
            return (ScheduleOperationResult.ItemNotFound, null);
        }

        target.Occurrence.ChangeStatus(status);
        await _occurrenceRepository.SaveChangesAsync();
        return (ScheduleOperationResult.Success, await GetItemViewAsync(date, itemId));
    }

    public async Task<(ScheduleOperationResult Result, ScheduleItemView? Item)> SetTaskAsync(
        DateOnly date, Guid itemId, Guid? taskId)
    {
        var target = await FindOrCreateOccurrenceAsync(date, itemId);
        if (target is null)
        {
            return (ScheduleOperationResult.ItemNotFound, null);
        }

        if (target.Kind != RoutineItemKind.Task)
        {
            return (ScheduleOperationResult.NotAllowedForKind, null);
        }

        if (taskId is not null && await _taskRepository.GetByIdAsync(taskId.Value) is null)
        {
            return (ScheduleOperationResult.TaskNotFound, null);
        }

        target.Occurrence.AssignTask(taskId);
        await _occurrenceRepository.SaveChangesAsync();
        return (ScheduleOperationResult.Success, await GetItemViewAsync(date, itemId));
    }

    public async Task<(ScheduleOperationResult Result, ScheduleItemView? Item)> SetActivityDoneAsync(
        DateOnly date, Guid itemId, Guid activityId, bool isDone)
    {
        var target = await FindOrCreateOccurrenceAsync(date, itemId);
        if (target is null)
        {
            return (ScheduleOperationResult.ItemNotFound, null);
        }

        if (target.Kind != RoutineItemKind.Activities)
        {
            return (ScheduleOperationResult.NotAllowedForKind, null);
        }

        var activity = target.Occurrence.FindActivity(activityId);
        if (activity is null)
        {
            return (ScheduleOperationResult.ActivityNotFound, null);
        }

        activity.SetDone(isDone);
        await _occurrenceRepository.SaveChangesAsync();
        return (ScheduleOperationResult.Success, await GetItemViewAsync(date, itemId));
    }

    public async Task<(ScheduleOperationResult Result, ScheduleItemView? Item)> AddActivityAsync(
        DateOnly date, Guid itemId, string title)
    {
        var target = await FindOrCreateOccurrenceAsync(date, itemId);
        if (target is null)
        {
            return (ScheduleOperationResult.ItemNotFound, null);
        }

        if (target.Kind != RoutineItemKind.Activities)
        {
            return (ScheduleOperationResult.NotAllowedForKind, null);
        }

        target.Occurrence.AddActivity(title);
        await _occurrenceRepository.SaveChangesAsync();
        return (ScheduleOperationResult.Success, await GetItemViewAsync(date, itemId));
    }

    public async Task<bool> RemoveActivityAsync(Guid occurrenceId, Guid activityId)
    {
        var occurrence = await _occurrenceRepository.GetByIdAsync(occurrenceId);
        if (occurrence is null || !occurrence.RemoveActivity(activityId))
        {
            return false;
        }

        await _occurrenceRepository.SaveChangesAsync();
        return true;
    }

    private async Task<ScheduleItemView?> GetItemViewAsync(DateOnly date, Guid itemId)
    {
        var day = (await GetWindowAsync(date, date)).Single();
        return day.Items.FirstOrDefault(i => i.Item.ItemId == itemId);
    }

    private async Task<OccurrenceTarget?> FindOrCreateOccurrenceAsync(DateOnly date, Guid itemId)
    {
        var byId = await _occurrenceRepository.GetByIdAsync(itemId);
        if (byId is not null)
        {
            return byId.RoutineItemId is null && byId.Date == date && !byId.IsCancelled
                ? new OccurrenceTarget(byId, byId.Kind ?? RoutineItemKind.Task)
                : null;
        }

        var routine = await _routineRepository.GetActiveOnAsync(date);
        var item = routine?.Items.FirstOrDefault(i => i.Id == itemId && i.OccursOn(date.DayOfWeek));
        if (item is null)
        {
            return null;
        }

        var existing = await _occurrenceRepository.GetByItemAndDateAsync(itemId, date);
        if (existing is not null)
        {
            return existing.IsCancelled ? null : new OccurrenceTarget(existing, item.Kind);
        }

        var created = Occurrence.ForItem(item, date);
        await _occurrenceRepository.AddAsync(created);
        return new OccurrenceTarget(created, item.Kind);
    }

    private async Task<Dictionary<(DateOnly Date, Guid ItemId), Guid>> BuildSuggestionsAsync(
        DateOnly from,
        List<Routine> routines,
        List<Occurrence> occurrences,
        List<ResolvedDay> days)
    {
        var suggestions = new Dictionary<(DateOnly, Guid), Guid>();
        var itemNames = routines.SelectMany(r => r.Items).ToDictionary(i => i.Id, i => i.Name);

        var pending = days
            .SelectMany(day => day.Items
                .Where(i => !i.IsOneOff && i.Kind == RoutineItemKind.Task && i.TaskId is null)
                .Select(i => (day.Date, i.ItemId, Name: itemNames[i.ItemId])))
            .ToList();

        if (pending.Count == 0)
        {
            return suggestions;
        }

        var windowTrails = occurrences
            .Where(o => o.TaskId is not null && o.RoutineItemId is not null && itemNames.ContainsKey(o.RoutineItemId.Value))
            .GroupBy(o => itemNames[o.RoutineItemId!.Value])
            .ToDictionary(g => g.Key, g => g.Select(o => new TaskTrail(o.Date, o.TaskId!.Value)).ToList());

        var previousTrails = new Dictionary<string, TaskTrail?>();
        foreach (var name in pending.Select(p => p.Name).Distinct())
        {
            previousTrails[name] = await _occurrenceRepository.GetLatestTaskTrailAsync(name, from);
        }

        foreach (var (date, itemId, name) in pending)
        {
            var trails = new List<TaskTrail>(windowTrails.GetValueOrDefault(name) ?? []);
            if (previousTrails[name] is { } previous)
            {
                trails.Add(previous);
            }

            var taskId = TaskSuggester.Pick(date, trails);
            if (taskId is not null)
            {
                suggestions[(date, itemId)] = taskId.Value;
            }
        }

        return suggestions;
    }

    private static ScheduleItemView ToView(
        DateOnly date,
        ResolvedItem item,
        Dictionary<Guid, HubTask> tasks,
        Dictionary<(DateOnly Date, Guid ItemId), Guid> suggestions)
    {
        var task = item.TaskId is { } taskId ? tasks.GetValueOrDefault(taskId) : null;

        HubTask? suggested = null;
        if (suggestions.TryGetValue((date, item.ItemId), out var suggestedId))
        {
            suggested = tasks.GetValueOrDefault(suggestedId);
            if (suggested?.Status == HubTaskStatus.Done)
            {
                suggested = null;
            }
        }

        return new ScheduleItemView(item, task, suggested);
    }

    private sealed record OccurrenceTarget(Occurrence Occurrence, RoutineItemKind Kind);
}
