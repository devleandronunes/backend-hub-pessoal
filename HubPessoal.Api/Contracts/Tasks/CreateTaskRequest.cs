namespace HubPessoal.Api.Contracts.Tasks;

public record CreateTaskRequest(string Title, string? Description, Guid? NoteId);
