using HubPessoal.Application.Models;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Routines;

public record RoutineItemRequest(
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    List<string>? Days,
    string Kind,
    List<string>? Activities)
{
    public RoutineItemInput ToInput() => new(
        Name,
        StartTime,
        EndTime,
        DaysOfWeekMask.FromDays((Days ?? []).Select(day => Enum.Parse<DayOfWeek>(day, ignoreCase: true))),
        Enum.Parse<RoutineItemKind>(Kind, ignoreCase: true),
        Activities ?? []);
}
