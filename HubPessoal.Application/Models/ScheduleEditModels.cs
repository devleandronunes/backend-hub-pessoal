using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Models;

public enum ScheduleEditScope { OnlyThisDay, FromThisDay, WholeRoutine }

public enum ScheduleEditAction { Create, Update, Delete }

public enum ScheduleEditResult
{
    Success,
    NoActiveRoutine,
    ItemNotFound,
    TaskNotFound,
    TaskNotAllowedForKind,
    DaysNotEditableForOneDay,
    KindNotEditableForOneDay,
    ActivitiesNotEditableForOneDay,
    OneOffRequiresOnlyThisDay
}

public record ScheduleEditCommand(
    ScheduleEditAction Action,
    DateOnly Date,
    ScheduleEditScope Scope,
    Guid? ItemId,
    string? Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    int? DaysOfWeek,
    RoutineItemKind? Kind,
    IReadOnlyList<string>? Activities,
    Guid? TaskId,
    string? NewRoutineName);

public record ScheduleEditSummary(
    ScheduleEditScope EffectiveScope,
    bool SplitsRoutine,
    string RoutineName,
    DateOnly? RoutineNewEndDate,
    string? NewRoutineName,
    DateOnly? NewRoutineStartDate,
    DateOnly? NewRoutineEndDate,
    int OccurrencesRepointed,
    int OccurrencesDeleted);

public record ScheduleEditOutcome(ScheduleEditResult Result, ScheduleEditSummary? Summary);
