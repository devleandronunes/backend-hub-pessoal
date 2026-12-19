using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Schedule;

public record ResolvedActivity(Guid Id, string Title, bool IsDone, int Position, bool IsExtra);

public record ResolvedItem(
    Guid ItemId,
    Guid? OccurrenceId,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    RoutineItemKind Kind,
    HubTaskStatus Status,
    Guid? TaskId,
    IReadOnlyList<ResolvedActivity>? Activities,
    bool IsOneOff,
    bool IsOverridden);

public record ResolvedDay(DateOnly Date, Routine? Routine, IReadOnlyList<ResolvedItem> Items);

public record TaskTrail(DateOnly Date, Guid TaskId);
