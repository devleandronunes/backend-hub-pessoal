using HubPessoal.Application.Models;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Schedule;

public record UpdateScheduleItemRequest(
    string Scope,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    List<string>? Days,
    string? Kind,
    List<string>? Activities,
    string? NewRoutineName)
{
    public ScheduleEditCommand ToCommand(DateOnly date, Guid itemId) => new(
        ScheduleEditAction.Update,
        date,
        Enum.Parse<ScheduleEditScope>(Scope, ignoreCase: true),
        itemId,
        Name,
        StartTime,
        EndTime,
        ScheduleEditRules.ToMask(Days),
        Kind is null ? null : Enum.Parse<RoutineItemKind>(Kind, ignoreCase: true),
        Activities,
        null,
        NewRoutineName);
}
