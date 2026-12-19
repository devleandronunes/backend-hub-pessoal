namespace HubPessoal.Domain.Entities;

public class HubTask
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public HubTaskStatus Status { get; private set; }
    public Guid? NoteId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private HubTask()
    {
    }

    public HubTask(string title, string description, Guid? noteId)
    {
        Id = Guid.NewGuid();
        Title = title;
        Description = description;
        NoteId = noteId;
        Status = HubTaskStatus.Todo;
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public void Update(string title, string description, Guid? noteId)
    {
        Title = title;
        Description = description;
        NoteId = noteId;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ChangeStatus(HubTaskStatus status)
    {
        Status = status;
        UpdatedAt = DateTime.UtcNow;
    }
}
