using FluentValidation;

namespace HubPessoal.Api.Contracts.Notes;

public class CreateNoteRequestValidator : AbstractValidator<CreateNoteRequest>
{
    public CreateNoteRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ResolveContent())
            .NotNull()
            .OverridePropertyName("Content")
            .WithMessage("O conteúdo deve ser enviado como texto puro ou Base64 válido.");
    }
}
