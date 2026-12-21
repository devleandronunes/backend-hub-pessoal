using HubPessoal.Application.Models;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Schedule;

public record PreviewScheduleEditRequest(
    string Action,
    DateOnly Date,
    Guid? ItemId,
    string Scope,
    string? Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    List<string>? Days,
    string? Kind,
    List<string>? Activities,
    Guid? TaskId,
    string? NewRoutineName)
{
    public ScheduleEditCommand ToCommand() => new(
        Enum.Parse<ScheduleEditAction>(Action, ignoreCase: true),
        Date,
        Enum.Parse<ScheduleEditScope>(Scope, ignoreCase: true),
        ItemId,
        Name,
        StartTime,
        EndTime,
        ScheduleEditRules.ToMask(Days),
        Kind is null ? null : Enum.Parse<RoutineItemKind>(Kind, ignoreCase: true),
        Activities,
        TaskId,
        NewRoutineName);

    public CreateScheduleItemRequest ToCreateRequest() => new(
        Date, Scope, Name ?? string.Empty, StartTime ?? default, EndTime ?? default, Days, Kind ?? string.Empty, Activities, TaskId, NewRoutineName);

    public UpdateScheduleItemRequest ToUpdateRequest() => new(
        Scope, Name ?? string.Empty, StartTime ?? default, EndTime ?? default, Days, Kind, Activities, NewRoutineName);
}
