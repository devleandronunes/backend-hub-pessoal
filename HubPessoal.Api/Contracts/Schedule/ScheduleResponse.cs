using HubPessoal.Api.Contracts.Tasks;
using HubPessoal.Application.Services;

namespace HubPessoal.Api.Contracts.Schedule;

public record ScheduleRoutineResponse(Guid Id, string Name, DateOnly StartDate, DateOnly? EndDate);

public record ScheduleActivityResponse(Guid Id, string Title, bool IsDone, int Position, bool IsExtra);

public record ScheduleItemResponse(
    Guid ItemId,
    Guid? OccurrenceId,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string Kind,
    string Status,
    TaskResponse? Task,
    TaskResponse? SuggestedTask,
    List<ScheduleActivityResponse>? Activities,
    bool IsOneOff,
    bool IsOverridden)
{
    public static ScheduleItemResponse FromView(ScheduleItemView view) => new(
        view.Item.ItemId,
        view.Item.OccurrenceId,
        view.Item.Name,
        view.Item.StartTime,
        view.Item.EndTime,
        view.Item.Kind.ToString(),
        view.Item.Status.ToString(),
        view.Task is null ? null : TaskResponse.FromEntity(view.Task),
        view.SuggestedTask is null ? null : TaskResponse.FromEntity(view.SuggestedTask),
        view.Item.Activities?
            .Select(a => new ScheduleActivityResponse(a.Id, a.Title, a.IsDone, a.Position, a.IsExtra))
            .ToList(),
        view.Item.IsOneOff,
        view.Item.IsOverridden);
}

public record ScheduleDayResponse(DateOnly Date, ScheduleRoutineResponse? Routine, List<ScheduleItemResponse> Items)
{
    public static ScheduleDayResponse FromView(ScheduleDayView view) => new(
        view.Date,
        view.Routine is null
            ? null
            : new ScheduleRoutineResponse(view.Routine.Id, view.Routine.Name, view.Routine.StartDate, view.Routine.EndDate),
        view.Items.Select(ScheduleItemResponse.FromView).ToList());
}

public record ScheduleResponse(List<ScheduleDayResponse> Days)
{
    public static ScheduleResponse FromViews(IEnumerable<ScheduleDayView> days) =>
        new(days.Select(ScheduleDayResponse.FromView).ToList());
}
