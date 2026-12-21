namespace HubPessoal.Domain.Entities;

public class RoutineItem
{
    public Guid Id { get; private set; }
    public Guid RoutineId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public int DaysOfWeek { get; private set; }
    public RoutineItemKind Kind { get; private set; }
    public List<ActivityTemplate> Activities { get; private set; } = new();

    private RoutineItem()
    {
    }

    public RoutineItem(
        Guid routineId,
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        int daysOfWeek,
        RoutineItemKind kind,
        IEnumerable<string> activityTitles)
    {
        Id = Guid.NewGuid();
        RoutineId = routineId;
        Name = name;
        StartTime = startTime;
        EndTime = endTime;
        DaysOfWeek = daysOfWeek;
        Kind = kind;
        ReplaceActivities(activityTitles);
    }

    public bool OccursOn(DayOfWeek day) => DaysOfWeekMask.Includes(DaysOfWeek, day);

    public void Update(
        string name,
        TimeOnly startTime,
        TimeOnly endTime,
        int daysOfWeek,
        RoutineItemKind kind,
        IEnumerable<string> activityTitles)
    {
        Name = name;
        StartTime = startTime;
        EndTime = endTime;
        DaysOfWeek = daysOfWeek;
        Kind = kind;
        ReplaceActivities(activityTitles);
    }

    public RoutineItem Duplicate(Guid routineId) =>
        new(routineId, Name, StartTime, EndTime, DaysOfWeek, Kind, ActivityTitles());

    public List<string> ActivityTitles() =>
        Activities.OrderBy(a => a.Position).Select(a => a.Title).ToList();

    private void ReplaceActivities(IEnumerable<string> activityTitles)
    {
        Activities.Clear();

        if (Kind != RoutineItemKind.Activities)
        {
            return;
        }

        var position = 0;
        foreach (var title in activityTitles)
        {
            Activities.Add(new ActivityTemplate(Id, title, position++));
        }
    }
}
