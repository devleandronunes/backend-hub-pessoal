using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Routines;

public record RoutineResponse(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly? EndDate,
    int ItemCount,
    int OccurrenceCount,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static RoutineResponse FromEntity(Routine routine, int occurrenceCount) => new(
        routine.Id,
        routine.Name,
        routine.StartDate,
        routine.EndDate,
        routine.Items.Count,
        occurrenceCount,
        routine.CreatedAt,
        routine.UpdatedAt);
}
