using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Routines;

public record RoutineResponse(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly? EndDate,
    int ItemCount,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static RoutineResponse FromEntity(Routine routine) => new(
        routine.Id,
        routine.Name,
        routine.StartDate,
        routine.EndDate,
        routine.Items.Count,
        routine.CreatedAt,
        routine.UpdatedAt);
}
