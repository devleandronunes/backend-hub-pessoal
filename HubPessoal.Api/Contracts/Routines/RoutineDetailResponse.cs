using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Routines;

public record RoutineDetailResponse(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly? EndDate,
    int OccurrenceCount,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    List<RoutineItemResponse> Items)
{
    public static RoutineDetailResponse FromEntity(Routine routine, int occurrenceCount) => new(
        routine.Id,
        routine.Name,
        routine.StartDate,
        routine.EndDate,
        occurrenceCount,
        routine.CreatedAt,
        routine.UpdatedAt,
        routine.Items
            .OrderBy(i => i.StartTime)
            .ThenBy(i => i.Name)
            .Select(RoutineItemResponse.FromEntity)
            .ToList());
}
