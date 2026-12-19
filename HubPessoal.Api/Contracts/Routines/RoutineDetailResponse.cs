using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Routines;

public record RoutineDetailResponse(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    List<RoutineItemResponse> Items)
{
    public static RoutineDetailResponse FromEntity(Routine routine) => new(
        routine.Id,
        routine.Name,
        routine.StartDate,
        routine.EndDate,
        routine.CreatedAt,
        routine.UpdatedAt,
        routine.Items
            .OrderBy(i => i.StartTime)
            .ThenBy(i => i.Name)
            .Select(RoutineItemResponse.FromEntity)
            .ToList());
}
