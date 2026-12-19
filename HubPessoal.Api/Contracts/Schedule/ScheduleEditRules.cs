using FluentValidation;
using HubPessoal.Application.Models;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Schedule;

public static class ScheduleEditRules
{
    public const int MaxActivities = 30;

    public static bool IsScope(string? value) =>
        value is not null && Enum.GetNames<ScheduleEditScope>().Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsAction(string? value) =>
        value is not null && Enum.GetNames<ScheduleEditAction>().Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsKind(string? value) =>
        value is not null && Enum.GetNames<RoutineItemKind>().Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsDayName(string? value) =>
        value is not null && Enum.GetNames<DayOfWeek>().Contains(value, StringComparer.OrdinalIgnoreCase);

    public static int? ToMask(List<string>? days) =>
        days is null ? null : DaysOfWeekMask.FromDays(days.Select(day => Enum.Parse<DayOfWeek>(day, ignoreCase: true)));

    public static IRuleBuilderOptions<T, string> MustBeScope<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(IsScope)
            .WithErrorCode("schedule_invalid_scope")
            .WithMessage("O escopo deve ser OnlyThisDay, FromThisDay ou WholeRoutine.");
}
