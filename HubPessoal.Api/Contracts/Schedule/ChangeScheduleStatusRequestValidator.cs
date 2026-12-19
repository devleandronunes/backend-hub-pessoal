using FluentValidation;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Schedule;

public class ChangeScheduleStatusRequestValidator : AbstractValidator<ChangeScheduleStatusRequest>
{
    public ChangeScheduleStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(status => Enum.GetNames<HubTaskStatus>().Contains(status, StringComparer.OrdinalIgnoreCase))
            .WithMessage("O status deve ser Todo, InProgress ou Done.");
    }
}
