using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Models;

public record RoutineItemInput(
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int DaysOfWeek,
    RoutineItemKind Kind,
    IReadOnlyList<string> Activities);
