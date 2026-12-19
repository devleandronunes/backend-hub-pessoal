using FluentValidation;

namespace HubPessoal.Api.Contracts.Schedule;

public class AddOccurrenceActivityRequestValidator : AbstractValidator<AddOccurrenceActivityRequest>
{
    public AddOccurrenceActivityRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(120);
    }
}
