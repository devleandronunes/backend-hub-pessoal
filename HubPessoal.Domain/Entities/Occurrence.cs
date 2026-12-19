namespace HubPessoal.Domain.Entities;

public class Occurrence
{
    public Guid Id { get; private set; }
    public DateOnly Date { get; private set; }
    public Guid? RoutineItemId { get; private set; }
    public string? Name { get; private set; }
    public TimeOnly? StartTime { get; private set; }
    public TimeOnly? EndTime { get; private set; }
    public RoutineItemKind? Kind { get; private set; }
    public bool IsCancelled { get; private set; }
    public HubTaskStatus Status { get; private set; }
    public Guid? TaskId { get; private set; }
    public List<OccurrenceActivity> Activities { get; private set; } = new();

    private Occurrence()
    {
    }

    public static Occurrence ForItem(RoutineItem item, DateOnly date)
    {
        var occurrence = new Occurrence
        {
            Id = Guid.NewGuid(),
            Date = date,
            RoutineItemId = item.Id,
            Status = HubTaskStatus.Todo
        };

        if (item.Kind == RoutineItemKind.Activities)
        {
            foreach (var template in item.Activities.OrderBy(a => a.Position))
            {
                occurrence.Activities.Add(
                    new OccurrenceActivity(occurrence.Id, template.Title, template.Position, template.Id));
            }
        }

        return occurrence;
    }

    public static Occurrence OneOff(
        DateOnly date,
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        RoutineItemKind kind,
        IEnumerable<string> activityTitles,
        Guid? taskId)
    {
        var occurrence = new Occurrence
        {
            Id = Guid.NewGuid(),
            Date = date,
            Name = name,
            StartTime = startTime,
            EndTime = endTime,
            Kind = kind,
            Status = HubTaskStatus.Todo,
            TaskId = kind == RoutineItemKind.Task ? taskId : null
        };

        if (kind == RoutineItemKind.Activities)
        {
            foreach (var title in activityTitles)
            {
                occurrence.AddActivity(title);
            }
        }

        return occurrence;
    }

    public void ChangeStatus(HubTaskStatus status) => Status = status;

    public void AssignTask(Guid? taskId) => TaskId = taskId;

    public void ApplyOverride(RoutineItem item, string name, TimeOnly startTime, TimeOnly endTime)
    {
        Name = name == item.Name ? null : name;
        StartTime = startTime == item.StartTime ? null : startTime;
        EndTime = endTime == item.EndTime ? null : endTime;
    }

    public void EditOneOff(string name, TimeOnly startTime, TimeOnly endTime)
    {
        Name = name;
        StartTime = startTime;
        EndTime = endTime;
    }

    public void Cancel() => IsCancelled = true;

    public void ReassignTo(Guid routineItemId) => RoutineItemId = routineItemId;

    public OccurrenceActivity? FindActivity(Guid id) =>
        Activities.FirstOrDefault(a => a.Id == id || a.TemplateId == id);

    public OccurrenceActivity AddActivity(string title)
    {
        var position = Activities.Count == 0 ? 0 : Activities.Max(a => a.Position) + 1;
        var activity = new OccurrenceActivity(Id, title, position);
        Activities.Add(activity);
        return activity;
    }

    public bool RemoveActivity(Guid id)
    {
        var activity = FindActivity(id);
        return activity is not null && Activities.Remove(activity);
    }
}
