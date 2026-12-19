namespace HubPessoal.Api.Contracts.Tasks;

public record UpdateTaskRequest(string Title, string? Description, Guid? NoteId);
