namespace HubPessoal.Domain.Entities;

public class OccurrenceActivity
{
    public Guid Id { get; private set; }
    public Guid OccurrenceId { get; private set; }
    public Guid? TemplateId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public bool IsDone { get; private set; }
    public int Position { get; private set; }

    private OccurrenceActivity()
    {
    }

    public OccurrenceActivity(Guid occurrenceId, string title, int position, Guid? templateId = null)
    {
        Id = Guid.NewGuid();
        OccurrenceId = occurrenceId;
        TemplateId = templateId;
        Title = title;
        Position = position;
    }

    public void SetDone(bool isDone) => IsDone = isDone;
}
