namespace HubPessoal.Application.Schedule;

public static class TaskSuggester
{
    public static Guid? Pick(DateOnly date, IEnumerable<TaskTrail> trails) =>
        trails
            .Where(t => t.Date < date)
            .OrderByDescending(t => t.Date)
            .Select(t => (Guid?)t.TaskId)
            .FirstOrDefault();
}
