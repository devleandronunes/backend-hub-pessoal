using FluentValidation;

namespace HubPessoal.Api.Contracts.Routines;

public class RoutineRequestValidator : AbstractValidator<RoutineRequest>
{
    public RoutineRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.StartDate)
            .NotEqual(DateOnly.MinValue)
            .WithErrorCode("routine_start_date_required")
            .WithMessage("A data inicial deve ser informada.");
        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.EndDate is not null)
            .WithErrorCode("routine_invalid_period")
            .WithMessage("A data final não pode ser anterior à inicial.");
    }
}
