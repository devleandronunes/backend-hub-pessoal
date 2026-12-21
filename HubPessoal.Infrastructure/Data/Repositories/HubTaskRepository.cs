using HubPessoal.Application.Interfaces;
using HubPessoal.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HubPessoal.Infrastructure.Data.Repositories;

public class HubTaskRepository : IHubTaskRepository
{
    private readonly AppDbContext _context;

    public HubTaskRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<HubTask?> GetByIdAsync(Guid id) => _context.Tasks.FirstOrDefaultAsync(t => t.Id == id);

    public Task<List<HubTask>> GetAllAsync() =>
        _context.Tasks
            .OrderByDescending(t => t.UpdatedAt)
            .ToListAsync();

    public Task<List<HubTask>> GetByIdsAsync(IReadOnlyCollection<Guid> ids) =>
        _context.Tasks.Where(t => ids.Contains(t.Id)).ToListAsync();

    public async Task AddAsync(HubTask task) => await _context.Tasks.AddAsync(task);

    public void Remove(HubTask task) => _context.Tasks.Remove(task);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
