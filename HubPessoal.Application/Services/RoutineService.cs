using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Models;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Services;

public enum CreateRoutineResult { Success, Overlap }
public enum UpdateRoutineResult { Success, NotFound, Overlap }
public enum DuplicateRoutineResult { Success, NotFound, Overlap }
public enum CreateRoutineItemResult { Success, RoutineNotFound }

public class RoutineService
{
    private readonly IRoutineRepository _routineRepository;

    public RoutineService(IRoutineRepository routineRepository)
    {
        _routineRepository = routineRepository;
    }

    public Task<List<Routine>> GetAllAsync() => _routineRepository.GetAllAsync();

    public Task<Routine?> GetByIdAsync(Guid id) => _routineRepository.GetByIdAsync(id);

    public Task<Routine?> GetActiveOnAsync(DateOnly date) => _routineRepository.GetActiveOnAsync(date);

    public async Task<(CreateRoutineResult Result, Routine? Routine)> CreateAsync(
        string name, DateOnly startDate, DateOnly? endDate)
    {
        if (await _routineRepository.HasOverlapAsync(startDate, endDate))
        {
            return (CreateRoutineResult.Overlap, null);
        }

        var routine = new Routine(name, startDate, endDate);
        await _routineRepository.AddAsync(routine);
        await _routineRepository.SaveChangesAsync();
        return (CreateRoutineResult.Success, routine);
    }

    public async Task<(UpdateRoutineResult Result, Routine? Routine)> UpdateAsync(
        Guid id, string name, DateOnly startDate, DateOnly? endDate)
    {
        var routine = await _routineRepository.GetByIdAsync(id);
        if (routine is null)
        {
            return (UpdateRoutineResult.NotFound, null);
        }

        if (await _routineRepository.HasOverlapAsync(startDate, endDate, id))
        {
            return (UpdateRoutineResult.Overlap, null);
        }

        routine.Update(name, startDate, endDate);
        await _routineRepository.SaveChangesAsync();
        return (UpdateRoutineResult.Success, routine);
    }

    public async Task<(DuplicateRoutineResult Result, Routine? Routine)> DuplicateAsync(
        Guid id, string name, DateOnly startDate, DateOnly? endDate)
    {
        var source = await _routineRepository.GetByIdAsync(id);
        if (source is null)
        {
            return (DuplicateRoutineResult.NotFound, null);
        }

        if (await _routineRepository.HasOverlapAsync(startDate, endDate))
        {
            return (DuplicateRoutineResult.Overlap, null);
        }

        var copy = source.Duplicate(name, startDate, endDate);
        await _routineRepository.AddAsync(copy);
        await _routineRepository.SaveChangesAsync();
        return (DuplicateRoutineResult.Success, copy);
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var routine = await _routineRepository.GetByIdAsync(id);
        if (routine is null)
        {
            return false;
        }

        _routineRepository.Remove(routine);
        await _routineRepository.SaveChangesAsync();
        return true;
    }

    public async Task<(CreateRoutineItemResult Result, RoutineItem? Item)> CreateItemAsync(
        Guid routineId, RoutineItemInput input)
    {
        var routine = await _routineRepository.GetByIdAsync(routineId);
        if (routine is null)
        {
            return (CreateRoutineItemResult.RoutineNotFound, null);
        }

        var item = new RoutineItem(
            routine.Id, input.Name, input.StartTime, input.EndTime, input.DaysOfWeek, input.Kind, input.Activities);
        await _routineRepository.AddItemAsync(item);
        await _routineRepository.SaveChangesAsync();
        return (CreateRoutineItemResult.Success, item);
    }

    public async Task<RoutineItem?> UpdateItemAsync(Guid itemId, RoutineItemInput input)
    {
        var item = await _routineRepository.GetItemByIdAsync(itemId);
        if (item is null)
        {
            return null;
        }

        item.Update(input.Name, input.StartTime, input.EndTime, input.DaysOfWeek, input.Kind, input.Activities);
        await _routineRepository.SaveChangesAsync();
        return item;
    }

    public async Task<bool> DeleteItemAsync(Guid itemId)
    {
        var item = await _routineRepository.GetItemByIdAsync(itemId);
        if (item is null)
        {
            return false;
        }

        _routineRepository.RemoveItem(item);
        await _routineRepository.SaveChangesAsync();
        return true;
    }
}
