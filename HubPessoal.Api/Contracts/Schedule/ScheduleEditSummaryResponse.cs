using HubPessoal.Application.Models;

namespace HubPessoal.Api.Contracts.Schedule;

public record ScheduleEditSummaryResponse(
    string EffectiveScope,
    bool SplitsRoutine,
    string RoutineName,
    DateOnly? RoutineNewEndDate,
    string? NewRoutineName,
    DateOnly? NewRoutineStartDate,
    DateOnly? NewRoutineEndDate,
    int OccurrencesRepointed,
    int OccurrencesDeleted)
{
    public static ScheduleEditSummaryResponse FromSummary(ScheduleEditSummary summary) => new(
        summary.EffectiveScope.ToString(),
        summary.SplitsRoutine,
        summary.RoutineName,
        summary.RoutineNewEndDate,
        summary.NewRoutineName,
        summary.NewRoutineStartDate,
        summary.NewRoutineEndDate,
        summary.OccurrencesRepointed,
        summary.OccurrencesDeleted);
}
