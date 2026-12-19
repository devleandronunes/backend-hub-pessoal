using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HubPessoal.Application.Models;
using HubPessoal.Application.Services;
using HubPessoal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HubPessoal.IntegrationTests;

public class ScheduleEditEndpointsTests : IClassFixture<ApiFixture>
{
    private static readonly string[] WeekdayNames = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];
    private static readonly string[] WorkActivities = ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"];
    private static readonly string[] SaturdayOnly = ["Saturday"];
    private static readonly string[] ThursdayOnly = ["Thursday"];
    private static readonly string[] MondayAndTuesday = ["Monday", "Tuesday"];
    private static readonly string[] MondayOnly = ["Monday"];

    private readonly ApiFixture _fixture;

    public ScheduleEditEndpointsTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task FromThisDay_OnDecember24_CreatesRoutineBAndKeepsTheHistory()
    {
        var seed = await SeedAsync();
        var client = seed.Client;
        var taskId = await CreateTaskAsync(client, "P2 da F2 do M2");
        await SetStatusAsync(client, "2026-12-22", seed.StudyId, "Done");
        await SetStatusAsync(client, "2026-12-24", seed.StudyId, "InProgress");
        await client.PutAsJsonAsync($"/schedule/2026-12-24/items/{seed.StudyId}/task", new { taskId });
        await SetStatusAsync(client, "2026-12-25", seed.StudyId, "Done");
        var firstTemplate = await FirstTemplateIdAsync(client, seed.RoutineId, seed.WorkId);
        await client.PatchAsJsonAsync($"/schedule/2026-12-25/items/{seed.WorkId}/activities/{firstTemplate}", new { isDone = true });

        var response = await client.PutAsJsonAsync($"/schedule/2026-12-24/items/{seed.StudyId}", new
        {
            scope = "FromThisDay",
            name = "Estudar C#",
            startTime = "08:00",
            endTime = "09:00",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var day = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2026-12-24", day.GetProperty("date").GetString());
        Assert.Equal("Rotina B", day.GetProperty("routine").GetProperty("name").GetString());
        var study = day.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("name").GetString() == "Estudar C#");
        Assert.Equal("08:00", study.GetProperty("startTime").GetString());
        Assert.Equal("InProgress", study.GetProperty("status").GetString());
        Assert.Equal(taskId, study.GetProperty("task").GetProperty("id").GetGuid());

        var routines = await client.GetFromJsonAsync<JsonElement>("/routines");
        Assert.Equal(2, routines.GetArrayLength());
        var routineB = routines[0];
        var routineA = routines[1];
        Assert.Equal("Rotina B", routineB.GetProperty("name").GetString());
        Assert.Equal("2026-12-24", routineB.GetProperty("startDate").GetString());
        Assert.Equal(JsonValueKind.Null, routineB.GetProperty("endDate").ValueKind);
        Assert.Equal("Rotina A", routineA.GetProperty("name").GetString());
        Assert.Equal("2026-12-14", routineA.GetProperty("startDate").GetString());
        Assert.Equal("2026-12-23", routineA.GetProperty("endDate").GetString());
        Assert.Equal(2, routineB.GetProperty("itemCount").GetInt32());
        Assert.Equal(2, routineA.GetProperty("itemCount").GetInt32());

        var before = await client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-14&to=2026-12-23");
        foreach (var beforeDay in before.GetProperty("days").EnumerateArray().Where(d => d.GetProperty("items").GetArrayLength() > 0))
        {
            var beforeStudy = beforeDay.GetProperty("items")[0];
            Assert.Equal("09:00", beforeStudy.GetProperty("startTime").GetString());
            Assert.Equal(seed.StudyId, beforeStudy.GetProperty("itemId").GetGuid());
        }

        var december22 = before.GetProperty("days")[8].GetProperty("items")[0];
        Assert.Equal("Done", december22.GetProperty("status").GetString());

        var after = await client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-24&to=2026-12-27");
        var thursday = after.GetProperty("days")[0].GetProperty("items")[0];
        var friday = after.GetProperty("days")[1].GetProperty("items");
        Assert.Equal("08:00", thursday.GetProperty("startTime").GetString());
        Assert.NotEqual(seed.StudyId, thursday.GetProperty("itemId").GetGuid());
        Assert.Equal("InProgress", thursday.GetProperty("status").GetString());
        Assert.Equal("Done", friday[0].GetProperty("status").GetString());
        Assert.Equal(
            [true, false, false],
            friday[1].GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("isDone").GetBoolean()));

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var oldOccurrence = await db.Occurrences.SingleAsync(o => o.Date == new DateOnly(2026, 12, 22));
        Assert.Equal(seed.StudyId, oldOccurrence.RoutineItemId);
        var newOccurrence = await db.Occurrences.SingleAsync(o => o.Date == new DateOnly(2026, 12, 24));
        Assert.NotEqual(seed.StudyId, newOccurrence.RoutineItemId);
        Assert.Equal(4, await db.Occurrences.CountAsync());
    }

    [Fact]
    public async Task FromThisDay_OnTheFirstDayOfTheRoutine_DoesNotCreateAnEmptyRoutine()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PutAsJsonAsync($"/schedule/2026-12-14/items/{seed.StudyId}", new
        {
            scope = "FromThisDay",
            name = "Estudar C#",
            startTime = "08:00",
            endTime = "09:00",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var routines = await seed.Client.GetFromJsonAsync<JsonElement>("/routines");
        Assert.Equal(1, routines.GetArrayLength());
        Assert.Equal("Rotina A", routines[0].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, routines[0].GetProperty("endDate").ValueKind);
        var day = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("08:00", day.GetProperty("items")[0].GetProperty("startTime").GetString());
    }

    [Fact]
    public async Task FromThisDay_WithARoutineScheduledAhead_KeepsItIntact()
    {
        var seed = await SeedAsync("2026-12-31");
        var client = seed.Client;
        var routineX = await CreateRoutineAsync(client, "Rotina de janeiro", "2027-01-01", null);
        var gymId = await CreateItemAsync(client, routineX, new
        {
            name = "Academia",
            startTime = "18:00",
            endTime = "19:00",
            days = MondayOnly,
            kind = "Task",
        });
        await SetStatusAsync(client, "2027-01-04", gymId, "Done");

        var response = await client.PutAsJsonAsync($"/schedule/2026-12-22/items/{seed.StudyId}", new
        {
            scope = "FromThisDay",
            name = "Estudar C#",
            startTime = "08:00",
            endTime = "09:00",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var routines = await client.GetFromJsonAsync<JsonElement>("/routines");
        Assert.Equal(3, routines.GetArrayLength());
        var january = routines[0];
        var split = routines[1];
        var original = routines[2];
        Assert.Equal("Rotina de janeiro", january.GetProperty("name").GetString());
        Assert.Equal("2027-01-01", january.GetProperty("startDate").GetString());
        Assert.Equal(JsonValueKind.Null, january.GetProperty("endDate").ValueKind);
        Assert.Equal(1, january.GetProperty("itemCount").GetInt32());
        Assert.Equal("Rotina B", split.GetProperty("name").GetString());
        Assert.Equal("2026-12-22", split.GetProperty("startDate").GetString());
        Assert.Equal("2026-12-31", split.GetProperty("endDate").GetString());
        Assert.Equal("2026-12-21", original.GetProperty("endDate").GetString());

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var januaryOccurrence = await db.Occurrences.SingleAsync(o => o.Date == new DateOnly(2027, 1, 4));
        Assert.Equal(gymId, januaryOccurrence.RoutineItemId);
    }

    [Fact]
    public async Task FromThisDay_WhenItFailsInTheMiddle_LeavesNothingHalfDone()
    {
        var seed = await SeedAsync();
        await SetStatusAsync(seed.Client, "2026-12-22", seed.StudyId, "Done");
        await SetStatusAsync(seed.Client, "2026-12-25", seed.StudyId, "Done");

        using (var scope = _fixture.Services.CreateScope())
        {
            var editService = scope.ServiceProvider.GetRequiredService<ScheduleEditService>();
            var command = new ScheduleEditCommand(
                ScheduleEditAction.Update,
                new DateOnly(2026, 12, 24),
                ScheduleEditScope.FromThisDay,
                seed.StudyId,
                new string('x', 121),
                new TimeOnly(8, 0),
                new TimeOnly(9, 0),
                null,
                null,
                null,
                null,
                null);

            await Assert.ThrowsAsync<DbUpdateException>(() => editService.ExecuteAsync(command));
        }

        using var verification = _fixture.Services.CreateScope();
        var db = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        var routine = await db.Routines.SingleAsync();
        Assert.Equal("Rotina A", routine.Name);
        Assert.Null(routine.EndDate);
        Assert.Equal(2, await db.RoutineItems.CountAsync());
        Assert.All(await db.Occurrences.ToListAsync(), o => Assert.Equal(seed.StudyId, o.RoutineItemId));
        Assert.Equal(2, await db.Occurrences.CountAsync());
    }

    [Fact]
    public async Task FromThisDay_Twice_NamesTheRoutinesBAndThenC()
    {
        var seed = await SeedAsync();

        await seed.Client.PutAsJsonAsync($"/schedule/2026-12-24/items/{seed.StudyId}", new
        {
            scope = "FromThisDay",
            name = "Estudar C#",
            startTime = "08:00",
            endTime = "09:00",
        });
        var routineB = (await seed.Client.GetFromJsonAsync<JsonElement>("/routines"))[0];
        var studyB = (await seed.Client.GetFromJsonAsync<JsonElement>($"/routines/{routineB.GetProperty("id").GetGuid()}"))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("name").GetString() == "Estudar C#")
            .GetProperty("id").GetGuid();
        await seed.Client.PutAsJsonAsync($"/schedule/2026-12-29/items/{studyB}", new
        {
            scope = "FromThisDay",
            name = "Estudar C#",
            startTime = "07:00",
            endTime = "08:00",
        });

        var routines = await seed.Client.GetFromJsonAsync<JsonElement>("/routines");
        Assert.Equal(
            ["Rotina C", "Rotina B", "Rotina A"],
            routines.EnumerateArray().Select(r => r.GetProperty("name").GetString()));
        Assert.Equal("2026-12-28", routines[1].GetProperty("endDate").GetString());
    }

    [Fact]
    public async Task OnlyThisDay_Edit_ChangesOnlyThatDay()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PutAsJsonAsync($"/schedule/2026-12-18/items/{seed.StudyId}", new
        {
            scope = "OnlyThisDay",
            name = "Estudar EF Core",
            startTime = "08:00",
            endTime = "09:30",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var week = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-17&to=2026-12-19");
        var thursday = week.GetProperty("days")[0].GetProperty("items")[0];
        var friday = week.GetProperty("days")[1].GetProperty("items")[0];
        Assert.Equal("Estudar C#", thursday.GetProperty("name").GetString());
        Assert.Equal("09:00", thursday.GetProperty("startTime").GetString());
        Assert.False(thursday.GetProperty("isOverridden").GetBoolean());
        Assert.Equal("Estudar EF Core", friday.GetProperty("name").GetString());
        Assert.Equal("08:00", friday.GetProperty("startTime").GetString());
        Assert.Equal("09:30", friday.GetProperty("endTime").GetString());
        Assert.True(friday.GetProperty("isOverridden").GetBoolean());
        Assert.Equal(0, week.GetProperty("days")[2].GetProperty("items").GetArrayLength());
        var routines = await seed.Client.GetFromJsonAsync<JsonElement>("/routines");
        Assert.Equal(1, routines.GetArrayLength());
    }

    [Fact]
    public async Task OnlyThisDay_Edit_WithDifferentDays_ReturnsDaysNotEditable()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PutAsJsonAsync($"/schedule/2026-12-18/items/{seed.StudyId}", new
        {
            scope = "OnlyThisDay",
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
            days = MondayAndTuesday,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("days_not_editable_for_one_day", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task OnlyThisDay_Delete_CancelsOnlyThatDay()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.DeleteAsync($"/schedule/2026-12-18/items/{seed.StudyId}?scope=OnlyThisDay");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var week = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-17&to=2026-12-18");
        Assert.Equal(2, week.GetProperty("days")[0].GetProperty("items").GetArrayLength());
        var friday = week.GetProperty("days")[1].GetProperty("items");
        Assert.Equal(["Trabalhar"], friday.EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True((await db.Occurrences.SingleAsync()).IsCancelled);
        Assert.Equal(2, await db.RoutineItems.CountAsync());
    }

    [Fact]
    public async Task OnlyThisDay_Create_AddsAOneOffItemThatCanBeDeleted()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PostAsJsonAsync("/schedule/items", new
        {
            date = "2026-12-18",
            scope = "OnlyThisDay",
            name = "Dentista",
            startTime = "08:00",
            endTime = "08:45",
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var day = await response.Content.ReadFromJsonAsync<JsonElement>();
        var oneOff = day.GetProperty("items")[0];
        Assert.Equal("Dentista", oneOff.GetProperty("name").GetString());
        Assert.True(oneOff.GetProperty("isOneOff").GetBoolean());
        var thursday = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-17&to=2026-12-17");
        Assert.Equal(2, thursday.GetProperty("days")[0].GetProperty("items").GetArrayLength());

        var oneOffId = oneOff.GetProperty("itemId").GetGuid();
        var deleted = await seed.Client.DeleteAsync($"/schedule/2026-12-18/items/{oneOffId}?scope=OnlyThisDay");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        var friday = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-18&to=2026-12-18");
        Assert.Equal(2, friday.GetProperty("days")[0].GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task WholeRoutine_Edit_ChangesEveryDayIncludingThePast()
    {
        var seed = await SeedAsync();
        await SetStatusAsync(seed.Client, "2026-12-15", seed.StudyId, "Done");

        var response = await seed.Client.PutAsJsonAsync($"/schedule/2026-12-24/items/{seed.StudyId}", new
        {
            scope = "WholeRoutine",
            name = "Estudar C# e .NET",
            startTime = "07:30",
            endTime = "09:00",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tuesday = (await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-15&to=2026-12-15"))
            .GetProperty("days")[0].GetProperty("items")[0];
        Assert.Equal("Estudar C# e .NET", tuesday.GetProperty("name").GetString());
        Assert.Equal("07:30", tuesday.GetProperty("startTime").GetString());
        Assert.Equal("Done", tuesday.GetProperty("status").GetString());
        var routines = await seed.Client.GetFromJsonAsync<JsonElement>("/routines");
        Assert.Equal(1, routines.GetArrayLength());
    }

    [Fact]
    public async Task WholeRoutine_Create_AddsTheItemToEveryMatchingDay()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PostAsJsonAsync("/schedule/items", new
        {
            date = "2026-12-19",
            scope = "WholeRoutine",
            name = "Revisão semanal",
            startTime = "10:00",
            endTime = "11:00",
            days = SaturdayOnly,
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Revisão semanal", created.GetProperty("items")[0].GetProperty("name").GetString());
        var nextSaturday = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-26&to=2026-12-26");
        Assert.Equal("Revisão semanal", nextSaturday.GetProperty("days")[0].GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task WholeRoutine_Delete_RemovesTheItemAndItsOccurrences()
    {
        var seed = await SeedAsync();
        await SetStatusAsync(seed.Client, "2026-12-15", seed.StudyId, "Done");
        await SetStatusAsync(seed.Client, "2026-12-16", seed.StudyId, "Done");

        var response = await seed.Client.DeleteAsync($"/schedule/2026-12-16/items/{seed.StudyId}?scope=WholeRoutine");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var week = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-14&to=2026-12-18");
        Assert.All(
            week.GetProperty("days").EnumerateArray(),
            day => Assert.Equal(["Trabalhar"], day.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString())));
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Occurrences.CountAsync());
    }

    [Fact]
    public async Task FromThisDay_Delete_RemovesTheFutureOccurrencesAndKeepsTheHistory()
    {
        var seed = await SeedAsync();
        await SetStatusAsync(seed.Client, "2026-12-22", seed.StudyId, "Done");
        await SetStatusAsync(seed.Client, "2026-12-25", seed.StudyId, "Done");

        var response = await seed.Client.DeleteAsync($"/schedule/2026-12-24/items/{seed.StudyId}?scope=FromThisDay");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var before = (await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-22&to=2026-12-22"))
            .GetProperty("days")[0].GetProperty("items");
        Assert.Equal("Done", before[0].GetProperty("status").GetString());
        Assert.Equal("Estudar C#", before[0].GetProperty("name").GetString());
        var after = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-24&to=2026-12-25");
        Assert.All(
            after.GetProperty("days").EnumerateArray(),
            day => Assert.Equal(["Trabalhar"], day.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString())));
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Occurrences.CountAsync());
    }

    [Fact]
    public async Task FromThisDay_Create_AddsTheItemOnlyFromThatDate()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PostAsJsonAsync("/schedule/items", new
        {
            date = "2026-12-24",
            scope = "FromThisDay",
            name = "Revisão",
            startTime = "16:00",
            endTime = "17:00",
            days = ThursdayOnly,
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var days = await seed.Client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-17&to=2026-12-31");
        var thursdays = days.GetProperty("days").EnumerateArray()
            .Where(d => d.GetProperty("date").GetString() is "2026-12-17" or "2026-12-24" or "2026-12-31")
            .Select(d => d.GetProperty("items").EnumerateArray().Any(i => i.GetProperty("name").GetString() == "Revisão"))
            .ToList();
        Assert.Equal([false, true, true], thursdays);
    }

    [Fact]
    public async Task Create_WithATaskOnTheReferenceDate_CreatesTheOccurrenceWithTheTask()
    {
        var seed = await SeedAsync();
        var taskId = await CreateTaskAsync(seed.Client, "Revisar backlog");

        var response = await seed.Client.PostAsJsonAsync("/schedule/items", new
        {
            date = "2026-12-19",
            scope = "WholeRoutine",
            name = "Revisão semanal",
            startTime = "10:00",
            endTime = "11:00",
            days = SaturdayOnly,
            kind = "Task",
            taskId,
        });

        var day = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(taskId, day.GetProperty("items")[0].GetProperty("task").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Preview_ReportsTheSplitWithoutSavingAnything()
    {
        var seed = await SeedAsync();
        await SetStatusAsync(seed.Client, "2026-12-24", seed.StudyId, "Done");
        await SetStatusAsync(seed.Client, "2026-12-25", seed.StudyId, "Done");

        var response = await seed.Client.PostAsJsonAsync("/schedule/preview", new
        {
            action = "Update",
            date = "2026-12-24",
            itemId = seed.StudyId,
            scope = "FromThisDay",
            name = "Estudar C#",
            startTime = "08:00",
            endTime = "09:00",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(summary.GetProperty("splitsRoutine").GetBoolean());
        Assert.Equal("FromThisDay", summary.GetProperty("effectiveScope").GetString());
        Assert.Equal("Rotina A", summary.GetProperty("routineName").GetString());
        Assert.Equal("2026-12-23", summary.GetProperty("routineNewEndDate").GetString());
        Assert.Equal("Rotina B", summary.GetProperty("newRoutineName").GetString());
        Assert.Equal("2026-12-24", summary.GetProperty("newRoutineStartDate").GetString());
        Assert.Equal(2, summary.GetProperty("occurrencesRepointed").GetInt32());

        var routines = await seed.Client.GetFromJsonAsync<JsonElement>("/routines");
        Assert.Equal(1, routines.GetArrayLength());
        Assert.Equal(JsonValueKind.Null, routines[0].GetProperty("endDate").ValueKind);
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.All(await db.Occurrences.ToListAsync(), o => Assert.Equal(seed.StudyId, o.RoutineItemId));
    }

    [Fact]
    public async Task Preview_OfAWholeRoutineDelete_ReportsTheOccurrencesThatWouldBeDeleted()
    {
        var seed = await SeedAsync();
        await SetStatusAsync(seed.Client, "2026-12-15", seed.StudyId, "Done");
        await SetStatusAsync(seed.Client, "2026-12-16", seed.StudyId, "Done");

        var response = await seed.Client.PostAsJsonAsync("/schedule/preview", new
        {
            action = "Delete",
            date = "2026-12-16",
            itemId = seed.StudyId,
            scope = "WholeRoutine",
        });

        var summary = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, summary.GetProperty("occurrencesDeleted").GetInt32());
        Assert.False(summary.GetProperty("splitsRoutine").GetBoolean());
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.Occurrences.CountAsync());
        Assert.Equal(2, await db.RoutineItems.CountAsync());
    }

    [Fact]
    public async Task Create_WithoutAnActiveRoutine_ReturnsNoActiveRoutine()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PostAsJsonAsync("/schedule/items", new
        {
            date = "2026-12-10",
            scope = "OnlyThisDay",
            name = "Dentista",
            startTime = "08:00",
            endTime = "09:00",
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("no_active_routine", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Update_OnADayTheItemDoesNotOccur_ReturnsNotFound()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PutAsJsonAsync($"/schedule/2026-12-19/items/{seed.StudyId}", new
        {
            scope = "WholeRoutine",
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("Weekly", "schedule_invalid_scope")]
    [InlineData("", "schedule_invalid_scope")]
    public async Task Update_WithInvalidScope_ReturnsBadRequestWithCode(string scope, string expectedCode)
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PutAsJsonAsync($"/schedule/2026-12-18/items/{seed.StudyId}", new
        {
            scope,
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expectedCode, problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Delete_WithoutScope_ReturnsBadRequestWithCode()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.DeleteAsync($"/schedule/2026-12-18/items/{seed.StudyId}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("schedule_invalid_scope", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Create_ForARoutineScope_WithoutDays_ReturnsDaysRequiredCode()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PostAsJsonAsync("/schedule/items", new
        {
            date = "2026-12-19",
            scope = "WholeRoutine",
            name = "Revisão",
            startTime = "10:00",
            endTime = "11:00",
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_item_days_required", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Preview_WithInvalidAction_ReturnsBadRequestWithCode()
    {
        var seed = await SeedAsync();

        var response = await seed.Client.PostAsJsonAsync("/schedule/preview", new
        {
            action = "Move",
            date = "2026-12-18",
            scope = "OnlyThisDay",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("schedule_invalid_action", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ScheduleEdits_WithoutToken_ReturnUnauthorized()
    {
        var client = _fixture.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/schedule/items", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/schedule/preview", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/schedule/2026-12-18/items/{Guid.NewGuid()}?scope=OnlyThisDay")).StatusCode);
    }

    private async Task<Seed> SeedAsync(string? routineEndDate = null)
    {
        await DatabaseReset.ClearScheduleAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", routineEndDate);
        var studyId = await CreateItemAsync(client, routineId, new
        {
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
            days = WeekdayNames,
            kind = "Task",
        });
        var workId = await CreateItemAsync(client, routineId, new
        {
            name = "Trabalhar",
            startTime = "10:00",
            endTime = "18:00",
            days = WeekdayNames,
            kind = "Activities",
            activities = WorkActivities,
        });

        return new Seed(client, routineId, studyId, workId);
    }

    private static async Task<Guid> CreateRoutineAsync(HttpClient client, string name, string startDate, string? endDate)
    {
        var response = await client.PostAsJsonAsync("/routines", new { name, startDate, endDate });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateItemAsync(HttpClient client, Guid routineId, object item)
    {
        var response = await client.PostAsJsonAsync($"/routines/{routineId}/items", item);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateTaskAsync(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync("/tasks", new { title });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task SetStatusAsync(HttpClient client, string date, Guid itemId, string status)
    {
        var response = await client.PatchAsJsonAsync($"/schedule/{date}/items/{itemId}/status", new { status });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<Guid> FirstTemplateIdAsync(HttpClient client, Guid routineId, Guid itemId)
    {
        var routine = await client.GetFromJsonAsync<JsonElement>($"/routines/{routineId}");
        return routine.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("id").GetGuid() == itemId)
            .GetProperty("activities")[0].GetProperty("id").GetGuid();
    }

    private sealed record Seed(HttpClient Client, Guid RoutineId, Guid StudyId, Guid WorkId);
}
