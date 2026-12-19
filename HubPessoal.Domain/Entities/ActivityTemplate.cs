namespace HubPessoal.Domain.Entities;

public class ActivityTemplate
{
    public Guid Id { get; private set; }
    public Guid RoutineItemId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public int Position { get; private set; }

    private ActivityTemplate()
    {
    }

    public ActivityTemplate(Guid routineItemId, string title, int position)
    {
        Id = Guid.NewGuid();
        RoutineItemId = routineItemId;
        Title = title;
        Position = position;
    }
}
