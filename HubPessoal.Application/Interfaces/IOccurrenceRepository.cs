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
    Task AddAsync(Occurrence occurrence);
    Task SaveChangesAsync();
}
