namespace HubPessoal.Domain.Entities;

public class Routine
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public List<RoutineItem> Items { get; private set; } = new();

    private Routine()
    {
    }

    public Routine(string name, DateOnly startDate, DateOnly? endDate)
    {
        Id = Guid.NewGuid();
        Name = name;
        StartDate = startDate;
        EndDate = endDate;
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public bool Contains(DateOnly date) =>
        StartDate <= date && (EndDate is null || EndDate >= date);

    public bool Overlaps(DateOnly startDate, DateOnly? endDate) =>
        (endDate is null || StartDate <= endDate) && (EndDate is null || EndDate >= startDate);

    public void Update(string name, DateOnly startDate, DateOnly? endDate)
    {
        Name = name;
        StartDate = startDate;
        EndDate = endDate;
        UpdatedAt = DateTime.UtcNow;
    }

    public void EndOn(DateOnly endDate)
    {
        EndDate = endDate;
        UpdatedAt = DateTime.UtcNow;
    }

    public Routine Duplicate(
        string name,
        DateOnly startDate,
        DateOnly? endDate,
        IDictionary<Guid, Guid>? itemMap = null)
    {
        var copy = new Routine(name, startDate, endDate);

        foreach (var item in Items)
        {
            var itemCopy = item.Duplicate(copy.Id);
            copy.Items.Add(itemCopy);
            itemMap?.Add(item.Id, itemCopy.Id);
        }

        return copy;
    }
}
