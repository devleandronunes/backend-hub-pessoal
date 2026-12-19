using HubPessoal.Application.Models;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Schedule;

public record CreateScheduleItemRequest(
    DateOnly Date,
    string Scope,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    List<string>? Days,
    string Kind,
    List<string>? Activities,
    Guid? TaskId,
    string? NewRoutineName)
{
    public ScheduleEditCommand ToCommand() => new(
        ScheduleEditAction.Create,
        Date,
        Enum.Parse<ScheduleEditScope>(Scope, ignoreCase: true),
        null,
        Name,
        StartTime,
        EndTime,
        ScheduleEditRules.ToMask(Days) ?? DaysOfWeekMask.FromDay(Date.DayOfWeek),
        Enum.Parse<RoutineItemKind>(Kind, ignoreCase: true),
        Activities ?? [],
        TaskId,
        NewRoutineName);
}
