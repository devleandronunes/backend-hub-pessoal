using FluentValidation;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Schedule;

public class CreateScheduleItemRequestValidator : AbstractValidator<CreateScheduleItemRequest>
{
    public CreateScheduleItemRequestValidator()
    {
        RuleFor(x => x.Scope).MustBeScope();

        RuleFor(x => x.Date)
            .NotEqual(DateOnly.MinValue)
            .WithErrorCode("schedule_date_required")
            .WithMessage("A data deve ser informada.");

        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);

        RuleFor(x => x.EndTime)
            .GreaterThan(x => x.StartTime)
            .WithErrorCode("routine_item_invalid_time_range")
            .WithMessage("O horário final deve ser depois do inicial.");

        RuleFor(x => x.Kind)
            .Must(ScheduleEditRules.IsKind)
            .WithErrorCode("routine_item_invalid_kind")
            .WithMessage("O tipo deve ser Task ou Activities.");

        RuleFor(x => x.Days)
            .NotEmpty()
            .When(x => !string.Equals(x.Scope, "OnlyThisDay", StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("routine_item_days_required")
            .WithMessage("Informe ao menos um dia da semana.");

        RuleForEach(x => x.Days)
            .Must(ScheduleEditRules.IsDayName)
            .WithErrorCode("routine_item_invalid_day")
            .WithMessage("Dia da semana inválido. Use Monday, Tuesday, Wednesday, Thursday, Friday, Saturday ou Sunday.");

        RuleFor(x => x.Activities)
            .Must(activities => activities is null || activities.Count == 0)
            .When(x => string.Equals(x.Kind, nameof(RoutineItemKind.Task), StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("routine_item_task_with_activities")
            .WithMessage("Item do tipo Task não aceita atividades.");

        RuleFor(x => x.Activities)
            .Must(activities => activities is null || activities.Count <= ScheduleEditRules.MaxActivities)
            .WithErrorCode("routine_item_too_many_activities")
            .WithMessage($"Um item aceita no máximo {ScheduleEditRules.MaxActivities} atividades.");

        RuleForEach(x => x.Activities).NotEmpty().MaximumLength(120);

        RuleFor(x => x.NewRoutineName).MaximumLength(80);
    }
}
