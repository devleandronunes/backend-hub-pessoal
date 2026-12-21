using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Services;
using HubPessoal.Domain.Entities;
using Moq;

namespace HubPessoal.UnitTests.Services;

public class HubTaskServiceTests
{
    private readonly Mock<IHubTaskRepository> _taskRepository = new();
    private readonly Mock<INoteRepository> _noteRepository = new();
    private readonly HubTaskService _sut;

    public HubTaskServiceTests()
    {
        _sut = new HubTaskService(_taskRepository.Object, _noteRepository.Object);
    }

    [Fact]
    public async Task CreateAsync_WithoutNote_CreatesTaskAsTodo()
    {
        var (result, task) = await _sut.CreateAsync("Estudar C#", "Capítulo 3", null);

        Assert.Equal(CreateHubTaskResult.Success, result);
        Assert.Equal(HubTaskStatus.Todo, task!.Status);
        _taskRepository.Verify(r => r.AddAsync(It.IsAny<HubTask>()), Times.Once);
        _taskRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithNonexistentNote_ReturnsNoteNotFound()
    {
        _noteRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Note?)null);

        var (result, task) = await _sut.CreateAsync("Estudar C#", string.Empty, Guid.NewGuid());

        Assert.Equal(CreateHubTaskResult.NoteNotFound, result);
        Assert.Null(task);
        _taskRepository.Verify(r => r.AddAsync(It.IsAny<HubTask>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithExistingNote_LinksTheNote()
    {
        var note = new Note("Nota", "conteúdo", null);
        _noteRepository.Setup(r => r.GetByIdAsync(note.Id)).ReturnsAsync(note);

        var (result, task) = await _sut.CreateAsync("Estudar C#", string.Empty, note.Id);

        Assert.Equal(CreateHubTaskResult.Success, result);
        Assert.Equal(note.Id, task!.NoteId);
    }

    [Fact]
    public async Task UpdateAsync_WithNonexistentTask_ReturnsNotFound()
    {
        _taskRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((HubTask?)null);

        var (result, task) = await _sut.UpdateAsync(Guid.NewGuid(), "Título", string.Empty, null);

        Assert.Equal(UpdateHubTaskResult.NotFound, result);
        Assert.Null(task);
    }

    [Fact]
    public async Task UpdateAsync_WithNonexistentNote_ReturnsNoteNotFound()
    {
        var existing = new HubTask("Título", string.Empty, null);
        _taskRepository.Setup(r => r.GetByIdAsync(existing.Id)).ReturnsAsync(existing);
        _noteRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Note?)null);

        var (result, _) = await _sut.UpdateAsync(existing.Id, "Novo", string.Empty, Guid.NewGuid());

        Assert.Equal(UpdateHubTaskResult.NoteNotFound, result);
        _taskRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithNullNoteId_UnlinksTheNote()
    {
        var existing = new HubTask("Título", string.Empty, Guid.NewGuid());
        _taskRepository.Setup(r => r.GetByIdAsync(existing.Id)).ReturnsAsync(existing);

        var (result, task) = await _sut.UpdateAsync(existing.Id, "Novo", "Descrição", null);

        Assert.Equal(UpdateHubTaskResult.Success, result);
        Assert.Null(task!.NoteId);
        Assert.Equal("Novo", task.Title);
    }

    [Theory]
    [InlineData(HubTaskStatus.InProgress)]
    [InlineData(HubTaskStatus.Done)]
    [InlineData(HubTaskStatus.Todo)]
    public async Task ChangeStatusAsync_AllowsAnyTransition(HubTaskStatus target)
    {
        var existing = new HubTask("Título", string.Empty, null);
        existing.ChangeStatus(HubTaskStatus.Done);
        _taskRepository.Setup(r => r.GetByIdAsync(existing.Id)).ReturnsAsync(existing);

        var task = await _sut.ChangeStatusAsync(existing.Id, target);

        Assert.Equal(target, task!.Status);
    }

    [Fact]
    public async Task ChangeStatusAsync_WithNonexistentTask_ReturnsNull()
    {
        _taskRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((HubTask?)null);

        var task = await _sut.ChangeStatusAsync(Guid.NewGuid(), HubTaskStatus.Done);

        Assert.Null(task);
    }

    [Fact]
    public async Task DeleteAsync_WithExistingTask_RemovesIt()
    {
        var existing = new HubTask("Título", string.Empty, null);
        _taskRepository.Setup(r => r.GetByIdAsync(existing.Id)).ReturnsAsync(existing);

        var deleted = await _sut.DeleteAsync(existing.Id);

        Assert.True(deleted);
        _taskRepository.Verify(r => r.Remove(existing), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WithNonexistentTask_ReturnsFalse()
    {
        _taskRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((HubTask?)null);

        var deleted = await _sut.DeleteAsync(Guid.NewGuid());

        Assert.False(deleted);
    }
}
