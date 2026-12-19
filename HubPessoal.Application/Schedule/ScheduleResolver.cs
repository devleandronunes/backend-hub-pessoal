using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Schedule;

public static class ScheduleResolver
{
    public static ResolvedDay ResolveDay(DateOnly date, Routine? routine, IEnumerable<Occurrence> occurrences)
    {
        var activeRoutine = routine is not null && routine.Contains(date) ? routine : null;
        var dayOccurrences = occurrences.Where(o => o.Date == date).ToList();
        var items = new List<ResolvedItem>();

        if (activeRoutine is not null)
        {
            foreach (var item in activeRoutine.Items.Where(i => i.OccursOn(date.DayOfWeek)))
            {
                var occurrence = dayOccurrences.FirstOrDefault(o => o.RoutineItemId == item.Id);
                if (occurrence is { IsCancelled: true })
                {
                    continue;
                }

                items.Add(ResolveRoutineItem(item, occurrence));
            }
        }

        items.AddRange(dayOccurrences
            .Where(o => o.RoutineItemId is null && !o.IsCancelled)
            .Select(ResolveOneOff));

        var ordered = items
            .OrderBy(i => i.StartTime)
            .ThenBy(i => i.EndTime)
            .ThenBy(i => i.Name)
            .ToList();

        return new ResolvedDay(date, activeRoutine, ordered);
    }

    private static ResolvedItem ResolveRoutineItem(RoutineItem item, Occurrence? occurrence)
    {
        IReadOnlyList<ResolvedActivity>? activities = null;
        if (item.Kind == RoutineItemKind.Activities)
        {
            activities = occurrence is not null
                ? FromOccurrence(occurrence)
                : item.Activities
                    .OrderBy(a => a.Position)
                    .Select(a => new ResolvedActivity(a.Id, a.Title, false, a.Position, false))
                    .ToList();
        }

        var isOverridden = occurrence is not null
            && (occurrence.Name is not null || occurrence.StartTime is not null || occurrence.EndTime is not null);

        return new ResolvedItem(
            item.Id,
            occurrence?.Id,
            occurrence?.Name ?? item.Name,
            occurrence?.StartTime ?? item.StartTime,
            occurrence?.EndTime ?? item.EndTime,
            item.Kind,
            occurrence?.Status ?? HubTaskStatus.Todo,
            occurrence?.TaskId,
            activities,
            IsOneOff: false,
            isOverridden);
    }

    private static ResolvedItem ResolveOneOff(Occurrence occurrence)
    {
        var kind = occurrence.Kind ?? RoutineItemKind.Task;

        return new ResolvedItem(
            occurrence.Id,
            occurrence.Id,
            occurrence.Name ?? string.Empty,
            occurrence.StartTime ?? TimeOnly.MinValue,
            occurrence.EndTime ?? TimeOnly.MinValue,
            kind,
            occurrence.Status,
            occurrence.TaskId,
            kind == RoutineItemKind.Activities ? FromOccurrence(occurrence) : null,
            IsOneOff: true,
            IsOverridden: false);
    }

    private static List<ResolvedActivity> FromOccurrence(Occurrence occurrence) =>
        occurrence.Activities
            .OrderBy(a => a.Position)
            .Select(a => new ResolvedActivity(a.Id, a.Title, a.IsDone, a.Position, a.TemplateId is null))
            .ToList();
}
