using HubPessoal.Application.Schedule;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Interfaces;

public interface IOccurrenceRepository
{
    Task<Occurrence?> GetByIdAsync(Guid id);
    Task<Dictionary<Guid, int>> CountByRoutinesAsync(IReadOnlyCollection<Guid> routineIds);
    Task<Occurrence?> GetByItemAndDateAsync(Guid routineItemId, DateOnly day);
    Task<List<Occurrence>> GetByDateRangeAsync(DateOnly rangeStart, DateOnly rangeEnd);
    Task<TaskTrail?> GetLatestTaskTrailAsync(string itemName, DateOnly before);
    Task<List<Occurrence>> GetFromDateForItemsAsync(IReadOnlyCollection<Guid> routineItemIds, DateOnly since);
    Task<int> CountByItemAsync(Guid routineItemId);
    Task AddAsync(Occurrence occurrence);
    void Remove(Occurrence occurrence);
    Task SaveChangesAsync();
}
