using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Interfaces;

public interface IRoutineRepository
{
    Task<Routine?> GetByIdAsync(Guid id);
    Task<List<Routine>> GetAllAsync();
    Task<Routine?> GetActiveOnAsync(DateOnly day);
    Task<List<Routine>> GetOverlappingAsync(DateOnly rangeStart, DateOnly rangeEnd);
    Task<bool> HasOverlapAsync(DateOnly startDate, DateOnly? endDate, Guid? excludeId = null);
    Task<List<string>> GetNamesAsync();
    Task<RoutineItem?> GetItemByIdAsync(Guid itemId);
    Task AddAsync(Routine routine);
    Task AddItemAsync(RoutineItem item);
    void Remove(Routine routine);
    void RemoveItem(RoutineItem item);
    Task SaveChangesAsync();
}
