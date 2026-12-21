using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Interfaces;

public interface IHubTaskRepository
{
    Task<HubTask?> GetByIdAsync(Guid id);
    Task<List<HubTask>> GetAllAsync();
    Task<List<HubTask>> GetByIdsAsync(IReadOnlyCollection<Guid> ids);
    Task AddAsync(HubTask task);
    void Remove(HubTask task);
    Task SaveChangesAsync();
}
