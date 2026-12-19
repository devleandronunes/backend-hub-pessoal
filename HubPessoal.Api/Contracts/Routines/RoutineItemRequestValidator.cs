using FluentValidation;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Routines;

public class RoutineItemRequestValidator : AbstractValidator<RoutineItemRequest>
{
    private const int MaxActivities = 30;

    public RoutineItemRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);

        RuleFor(x => x.EndTime)
            .GreaterThan(x => x.StartTime)
            .WithErrorCode("routine_item_invalid_time_range")
            .WithMessage("O horário final deve ser depois do inicial.");

        RuleFor(x => x.Days)
            .NotEmpty()
            .WithErrorCode("routine_item_days_required")
            .WithMessage("Informe ao menos um dia da semana.");

        RuleForEach(x => x.Days)
            .Must(IsDayName)
            .WithErrorCode("routine_item_invalid_day")
            .WithMessage("Dia da semana inválido. Use Monday, Tuesday, Wednesday, Thursday, Friday, Saturday ou Sunday.");

        RuleFor(x => x.Kind)
            .NotEmpty()
            .Must(kind => Enum.GetNames<RoutineItemKind>().Contains(kind, StringComparer.OrdinalIgnoreCase))
            .WithErrorCode("routine_item_invalid_kind")
            .WithMessage("O tipo deve ser Task ou Activities.");

        RuleFor(x => x.Activities)
            .Must(activities => activities is null || activities.Count == 0)
            .When(x => string.Equals(x.Kind, nameof(RoutineItemKind.Task), StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("routine_item_task_with_activities")
            .WithMessage("Item do tipo Task não aceita atividades.");

        RuleFor(x => x.Activities)
            .Must(activities => activities is null || activities.Count <= MaxActivities)
            .WithErrorCode("routine_item_too_many_activities")
            .WithMessage($"Um item aceita no máximo {MaxActivities} atividades.");

        RuleForEach(x => x.Activities)
            .NotEmpty()
            .MaximumLength(120);
    }

    private static bool IsDayName(string day) =>
        Enum.GetNames<DayOfWeek>().Contains(day, StringComparer.OrdinalIgnoreCase);
}
