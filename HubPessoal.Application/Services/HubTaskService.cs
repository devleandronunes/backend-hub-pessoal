using HubPessoal.Application.Interfaces;
using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Services;

public enum CreateHubTaskResult { Success, NoteNotFound }
public enum UpdateHubTaskResult { Success, NotFound, NoteNotFound }

public class HubTaskService
{
    private readonly IHubTaskRepository _taskRepository;
    private readonly INoteRepository _noteRepository;

    public HubTaskService(IHubTaskRepository taskRepository, INoteRepository noteRepository)
    {
        _taskRepository = taskRepository;
        _noteRepository = noteRepository;
    }

    public Task<List<HubTask>> GetAllAsync() => _taskRepository.GetAllAsync();

    public Task<HubTask?> GetByIdAsync(Guid id) => _taskRepository.GetByIdAsync(id);

    public async Task<(CreateHubTaskResult Result, HubTask? Task)> CreateAsync(string title, string description, Guid? noteId)
    {
        if (noteId is not null && await _noteRepository.GetByIdAsync(noteId.Value) is null)
        {
            return (CreateHubTaskResult.NoteNotFound, null);
        }

        var task = new HubTask(title, description, noteId);
        await _taskRepository.AddAsync(task);
        await _taskRepository.SaveChangesAsync();
        return (CreateHubTaskResult.Success, task);
    }

    public async Task<(UpdateHubTaskResult Result, HubTask? Task)> UpdateAsync(Guid id, string title, string description, Guid? noteId)
    {
        var task = await _taskRepository.GetByIdAsync(id);
        if (task is null)
        {
            return (UpdateHubTaskResult.NotFound, null);
        }

        if (noteId is not null && await _noteRepository.GetByIdAsync(noteId.Value) is null)
        {
            return (UpdateHubTaskResult.NoteNotFound, null);
        }

        task.Update(title, description, noteId);
        await _taskRepository.SaveChangesAsync();
        return (UpdateHubTaskResult.Success, task);
    }

    public async Task<HubTask?> ChangeStatusAsync(Guid id, HubTaskStatus status)
    {
        var task = await _taskRepository.GetByIdAsync(id);
        if (task is null)
        {
            return null;
        }

        task.ChangeStatus(status);
        await _taskRepository.SaveChangesAsync();
        return task;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var task = await _taskRepository.GetByIdAsync(id);
        if (task is null)
        {
            return false;
        }

        _taskRepository.Remove(task);
        await _taskRepository.SaveChangesAsync();
        return true;
    }
}
