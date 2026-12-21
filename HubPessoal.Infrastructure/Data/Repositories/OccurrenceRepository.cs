using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Schedule;
using HubPessoal.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HubPessoal.Infrastructure.Data.Repositories;

public class OccurrenceRepository : IOccurrenceRepository
{
    private readonly AppDbContext _context;

    public OccurrenceRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<Occurrence?> GetByIdAsync(Guid id) =>
        _context.Occurrences
            .Include(o => o.Activities)
            .FirstOrDefaultAsync(o => o.Id == id);

    public Task<Dictionary<Guid, int>> CountByRoutinesAsync(IReadOnlyCollection<Guid> routineIds) =>
        (from occurrence in _context.Occurrences
         join item in _context.RoutineItems on occurrence.RoutineItemId equals item.Id
         where routineIds.Contains(item.RoutineId)
         group occurrence by item.RoutineId into grouped
         select new { RoutineId = grouped.Key, Total = grouped.Count() })
        .ToDictionaryAsync(x => x.RoutineId, x => x.Total);

    public Task<Occurrence?> GetByItemAndDateAsync(Guid routineItemId, DateOnly day) =>
        _context.Occurrences
            .Include(o => o.Activities)
            .FirstOrDefaultAsync(o => o.RoutineItemId == routineItemId && o.Date == day);

    public Task<List<Occurrence>> GetByDateRangeAsync(DateOnly rangeStart, DateOnly rangeEnd) =>
        _context.Occurrences
            .Include(o => o.Activities)
            .Where(o => o.Date >= rangeStart && o.Date <= rangeEnd)
            .ToListAsync();

    public Task<TaskTrail?> GetLatestTaskTrailAsync(string itemName, DateOnly before) =>
        (from occurrence in _context.Occurrences
         join item in _context.RoutineItems on occurrence.RoutineItemId equals item.Id
         where item.Name == itemName
            && item.Kind == RoutineItemKind.Task
            && occurrence.TaskId != null
            && occurrence.Date < before
         orderby occurrence.Date descending
         select new TaskTrail(occurrence.Date, occurrence.TaskId!.Value))
        .FirstOrDefaultAsync();

    public Task<List<Occurrence>> GetFromDateForItemsAsync(IReadOnlyCollection<Guid> routineItemIds, DateOnly since) =>
        _context.Occurrences
            .Where(o => o.RoutineItemId != null && routineItemIds.Contains(o.RoutineItemId.Value) && o.Date >= since)
            .ToListAsync();

    public Task<int> CountByItemAsync(Guid routineItemId) =>
        _context.Occurrences.CountAsync(o => o.RoutineItemId == routineItemId);

    public async Task AddAsync(Occurrence occurrence) => await _context.Occurrences.AddAsync(occurrence);

    public void Remove(Occurrence occurrence) => _context.Occurrences.Remove(occurrence);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
