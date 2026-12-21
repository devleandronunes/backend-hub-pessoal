using HubPessoal.Domain.Entities;

namespace HubPessoal.Api.Contracts.Tasks;

public record TaskResponse(
    Guid Id,
    string Title,
    string Description,
    string Status,
    Guid? NoteId,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static TaskResponse FromEntity(HubTask task) => new(
        task.Id,
        task.Title,
        task.Description,
        task.Status.ToString(),
        task.NoteId,
        task.CreatedAt,
        task.UpdatedAt);
}
