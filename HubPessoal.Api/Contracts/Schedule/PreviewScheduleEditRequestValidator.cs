using FluentValidation;

namespace HubPessoal.Api.Contracts.Schedule;

public class PreviewScheduleEditRequestValidator : AbstractValidator<PreviewScheduleEditRequest>
{
    public PreviewScheduleEditRequestValidator(
        IValidator<CreateScheduleItemRequest> createValidator,
        IValidator<UpdateScheduleItemRequest> updateValidator)
    {
        RuleFor(x => x.Action)
            .Must(ScheduleEditRules.IsAction)
            .WithErrorCode("schedule_invalid_action")
            .WithMessage("A ação deve ser Create, Update ou Delete.");

        RuleFor(x => x.Scope).MustBeScope();

        RuleFor(x => x.ItemId)
            .NotNull()
            .When(x => IsAction(x, "Update") || IsAction(x, "Delete"))
            .WithErrorCode("schedule_item_required")
            .WithMessage("O item deve ser informado.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .When(x => IsAction(x, "Create") || IsAction(x, "Update"));

        RuleFor(x => x.StartTime)
            .NotNull()
            .When(x => IsAction(x, "Create") || IsAction(x, "Update"));

        RuleFor(x => x.EndTime)
            .NotNull()
            .When(x => IsAction(x, "Create") || IsAction(x, "Update"));

        RuleFor(x => x).CustomAsync(async (request, context, cancellation) =>
        {
            var failures = IsAction(request, "Create")
                ? (await createValidator.ValidateAsync(request.ToCreateRequest(), cancellation)).Errors
                : IsAction(request, "Update")
                    ? (await updateValidator.ValidateAsync(request.ToUpdateRequest(), cancellation)).Errors
                    : [];

            foreach (var failure in failures)
            {
                context.AddFailure(failure);
            }
        });
    }

    private static bool IsAction(PreviewScheduleEditRequest request, string action) =>
        string.Equals(request.Action, action, StringComparison.OrdinalIgnoreCase);
}
