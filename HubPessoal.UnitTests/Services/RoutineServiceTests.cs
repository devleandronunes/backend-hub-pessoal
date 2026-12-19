using HubPessoal.Application.Interfaces;
using HubPessoal.Application.Models;
using HubPessoal.Application.Services;
using HubPessoal.Domain.Entities;
using Moq;

namespace HubPessoal.UnitTests.Services;

public class RoutineServiceTests
{
    private static readonly DateOnly Dec14 = new(2026, 12, 14);
    private static readonly DateOnly Dec23 = new(2026, 12, 23);
    private static readonly DateOnly Dec24 = new(2026, 12, 24);

    private readonly Mock<IRoutineRepository> _routineRepository = new();
    private readonly RoutineService _sut;

    public RoutineServiceTests()
    {
        _sut = new RoutineService(_routineRepository.Object);
    }

    [Fact]
    public async Task CreateAsync_WithoutOverlap_CreatesTheRoutine()
    {
        _routineRepository.Setup(r => r.HasOverlapAsync(Dec14, Dec23, null)).ReturnsAsync(false);

        var (result, routine) = await _sut.CreateAsync("Rotina A", Dec14, Dec23);

        Assert.Equal(CreateRoutineResult.Success, result);
        Assert.Equal("Rotina A", routine!.Name);
        _routineRepository.Verify(r => r.AddAsync(It.IsAny<Routine>()), Times.Once);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithOverlap_ReturnsOverlapAndDoesNotSave()
    {
        _routineRepository.Setup(r => r.HasOverlapAsync(Dec14, null, null)).ReturnsAsync(true);

        var (result, routine) = await _sut.CreateAsync("Rotina B", Dec14, null);

        Assert.Equal(CreateRoutineResult.Overlap, result);
        Assert.Null(routine);
        _routineRepository.Verify(r => r.AddAsync(It.IsAny<Routine>()), Times.Never);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithNonexistentRoutine_ReturnsNotFound()
    {
        _routineRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Routine?)null);

        var (result, _) = await _sut.UpdateAsync(Guid.NewGuid(), "Rotina A", Dec14, Dec23);

        Assert.Equal(UpdateRoutineResult.NotFound, result);
    }

    [Fact]
    public async Task UpdateAsync_ChecksTheOverlapIgnoringTheRoutineItself()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);
        _routineRepository.Setup(r => r.GetByIdAsync(routine.Id)).ReturnsAsync(routine);
        _routineRepository.Setup(r => r.HasOverlapAsync(Dec14, Dec24, routine.Id)).ReturnsAsync(false);

        var (result, updated) = await _sut.UpdateAsync(routine.Id, "Rotina A", Dec14, Dec24);

        Assert.Equal(UpdateRoutineResult.Success, result);
        Assert.Equal(Dec24, updated!.EndDate);
    }

    [Fact]
    public async Task UpdateAsync_WhenTheNewPeriodInvadesAnotherRoutine_ReturnsOverlap()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);
        _routineRepository.Setup(r => r.GetByIdAsync(routine.Id)).ReturnsAsync(routine);
        _routineRepository.Setup(r => r.HasOverlapAsync(Dec14, null, routine.Id)).ReturnsAsync(true);

        var (result, _) = await _sut.UpdateAsync(routine.Id, "Rotina A", Dec14, null);

        Assert.Equal(UpdateRoutineResult.Overlap, result);
        Assert.Equal(Dec23, routine.EndDate);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task DuplicateAsync_WithNonexistentSource_ReturnsNotFound()
    {
        _routineRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Routine?)null);

        var (result, _) = await _sut.DuplicateAsync(Guid.NewGuid(), "Rotina B", Dec24, null);

        Assert.Equal(DuplicateRoutineResult.NotFound, result);
    }

    [Fact]
    public async Task DuplicateAsync_WithOverlap_ReturnsOverlap()
    {
        var source = new Routine("Rotina A", Dec14, Dec23);
        _routineRepository.Setup(r => r.GetByIdAsync(source.Id)).ReturnsAsync(source);
        _routineRepository.Setup(r => r.HasOverlapAsync(Dec14, Dec23, null)).ReturnsAsync(true);

        var (result, _) = await _sut.DuplicateAsync(source.Id, "Rotina B", Dec14, Dec23);

        Assert.Equal(DuplicateRoutineResult.Overlap, result);
        _routineRepository.Verify(r => r.AddAsync(It.IsAny<Routine>()), Times.Never);
    }

    [Fact]
    public async Task DuplicateAsync_CopiesItemsIntoTheNewRoutine()
    {
        var source = new Routine("Rotina A", Dec14, Dec23);
        source.Items.Add(new RoutineItem(
            source.Id, "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []));
        _routineRepository.Setup(r => r.GetByIdAsync(source.Id)).ReturnsAsync(source);
        _routineRepository.Setup(r => r.HasOverlapAsync(Dec24, null, null)).ReturnsAsync(false);

        var (result, copy) = await _sut.DuplicateAsync(source.Id, "Rotina B", Dec24, null);

        Assert.Equal(DuplicateRoutineResult.Success, result);
        Assert.Equal("Rotina B", copy!.Name);
        Assert.Single(copy.Items);
        _routineRepository.Verify(r => r.AddAsync(copy), Times.Once);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WithExistingRoutine_RemovesIt()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);
        _routineRepository.Setup(r => r.GetByIdAsync(routine.Id)).ReturnsAsync(routine);

        var deleted = await _sut.DeleteAsync(routine.Id);

        Assert.True(deleted);
        _routineRepository.Verify(r => r.Remove(routine), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WithNonexistentRoutine_ReturnsFalse()
    {
        _routineRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Routine?)null);

        Assert.False(await _sut.DeleteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task CreateItemAsync_WithNonexistentRoutine_ReturnsRoutineNotFound()
    {
        _routineRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((Routine?)null);

        var (result, item) = await _sut.CreateItemAsync(Guid.NewGuid(), StudyInput());

        Assert.Equal(CreateRoutineItemResult.RoutineNotFound, result);
        Assert.Null(item);
    }

    [Fact]
    public async Task CreateItemAsync_CreatesTheItemInTheRoutine()
    {
        var routine = new Routine("Rotina A", Dec14, Dec23);
        _routineRepository.Setup(r => r.GetByIdAsync(routine.Id)).ReturnsAsync(routine);

        var (result, item) = await _sut.CreateItemAsync(routine.Id, StudyInput());

        Assert.Equal(CreateRoutineItemResult.Success, result);
        Assert.Equal(routine.Id, item!.RoutineId);
        Assert.Equal(DaysOfWeekMask.Weekdays, item.DaysOfWeek);
        _routineRepository.Verify(r => r.AddItemAsync(item), Times.Once);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task UpdateItemAsync_WithNonexistentItem_ReturnsNull()
    {
        _routineRepository.Setup(r => r.GetItemByIdAsync(It.IsAny<Guid>())).ReturnsAsync((RoutineItem?)null);

        Assert.Null(await _sut.UpdateItemAsync(Guid.NewGuid(), StudyInput()));
    }

    [Fact]
    public async Task UpdateItemAsync_AppliesTheNewValues()
    {
        var item = new RoutineItem(
            Guid.NewGuid(), "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
        _routineRepository.Setup(r => r.GetItemByIdAsync(item.Id)).ReturnsAsync(item);

        var updated = await _sut.UpdateItemAsync(item.Id, new RoutineItemInput(
            "Estudar Docker", new TimeOnly(8, 0), new TimeOnly(9, 0), DaysOfWeekMask.FromDay(DayOfWeek.Monday), RoutineItemKind.Task, []));

        Assert.Equal("Estudar Docker", updated!.Name);
        Assert.Equal(new TimeOnly(8, 0), updated.StartTime);
        Assert.Equal(1, updated.DaysOfWeek);
        _routineRepository.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task DeleteItemAsync_WithExistingItem_RemovesIt()
    {
        var item = new RoutineItem(
            Guid.NewGuid(), "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
        _routineRepository.Setup(r => r.GetItemByIdAsync(item.Id)).ReturnsAsync(item);

        Assert.True(await _sut.DeleteItemAsync(item.Id));
        _routineRepository.Verify(r => r.RemoveItem(item), Times.Once);
    }

    [Fact]
    public async Task DeleteItemAsync_WithNonexistentItem_ReturnsFalse()
    {
        _routineRepository.Setup(r => r.GetItemByIdAsync(It.IsAny<Guid>())).ReturnsAsync((RoutineItem?)null);

        Assert.False(await _sut.DeleteItemAsync(Guid.NewGuid()));
    }

    private static RoutineItemInput StudyInput() => new(
        "Estudar C#", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []);
}
