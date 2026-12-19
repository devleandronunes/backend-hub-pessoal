using FluentValidation;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Tasks;

public class ChangeTaskStatusRequestValidator : AbstractValidator<ChangeTaskStatusRequest>
{
    public ChangeTaskStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(status => Enum.GetNames<HubTaskStatus>().Contains(status, StringComparer.OrdinalIgnoreCase))
            .WithMessage("O status deve ser Todo, InProgress ou Done.");
    }
}
