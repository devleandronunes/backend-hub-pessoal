using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Routines;

public record ActivityTemplateResponse(Guid Id, string Title, int Position);

public record RoutineItemResponse(
    Guid Id,
    Guid RoutineId,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    List<string> Days,
    string Kind,
    List<ActivityTemplateResponse> Activities)
{
    public static RoutineItemResponse FromEntity(RoutineItem item) => new(
        item.Id,
        item.RoutineId,
        item.Name,
        item.StartTime,
        item.EndTime,
        DaysOfWeekMask.ToDays(item.DaysOfWeek).Select(day => day.ToString()).ToList(),
        item.Kind.ToString(),
        item.Activities
            .OrderBy(a => a.Position)
            .Select(a => new ActivityTemplateResponse(a.Id, a.Title, a.Position))
            .ToList());
}
