using HubPessoal.Application.Interfaces;
using HubPessoal.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HubPessoal.Infrastructure.Data.Repositories;

public class RoutineRepository : IRoutineRepository
{
    private readonly AppDbContext _context;

    public RoutineRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<Routine?> GetByIdAsync(Guid id) =>
        _context.Routines
            .Include(r => r.Items)
            .ThenInclude(i => i.Activities)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == id);

    public Task<List<Routine>> GetAllAsync() =>
        _context.Routines
            .Include(r => r.Items)
            .OrderByDescending(r => r.StartDate)
            .ToListAsync();

    public Task<Routine?> GetActiveOnAsync(DateOnly day) =>
        _context.Routines
            .Include(r => r.Items)
            .ThenInclude(i => i.Activities)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.StartDate <= day && (r.EndDate == null || r.EndDate >= day));

    public Task<List<Routine>> GetOverlappingAsync(DateOnly rangeStart, DateOnly rangeEnd) =>
        _context.Routines
            .Include(r => r.Items)
            .ThenInclude(i => i.Activities)
            .AsSplitQuery()
            .Where(r => r.StartDate <= rangeEnd && (r.EndDate == null || r.EndDate >= rangeStart))
            .OrderBy(r => r.StartDate)
            .ToListAsync();

    public Task<bool> HasOverlapAsync(DateOnly startDate, DateOnly? endDate, Guid? excludeId = null) =>
        _context.Routines.AnyAsync(r =>
            (excludeId == null || r.Id != excludeId) &&
            (endDate == null || r.StartDate <= endDate) &&
            (r.EndDate == null || r.EndDate >= startDate));

    public Task<List<string>> GetNamesAsync() =>
        _context.Routines.Select(r => r.Name).ToListAsync();

    public Task<RoutineItem?> GetItemByIdAsync(Guid itemId) =>
        _context.RoutineItems
            .Include(i => i.Activities)
            .FirstOrDefaultAsync(i => i.Id == itemId);

    public async Task AddAsync(Routine routine) => await _context.Routines.AddAsync(routine);

    public async Task AddItemAsync(RoutineItem item) => await _context.RoutineItems.AddAsync(item);

    public void Remove(Routine routine) => _context.Routines.Remove(routine);

    public void RemoveItem(RoutineItem item) => _context.RoutineItems.Remove(item);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
