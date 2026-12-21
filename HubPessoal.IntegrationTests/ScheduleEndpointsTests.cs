using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HubPessoal.Domain.Entities;
using HubPessoal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HubPessoal.IntegrationTests;

public class ScheduleEndpointsTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public ScheduleEndpointsTests(ApiFixture fixture) => _fixture = fixture;

    private static readonly string[] WeekdayNames = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];
    private static readonly string[] WorkActivities = ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"];
    private static readonly string[] ReplacementActivities = ["Reunião de equipe"];

    [Fact]
    public async Task GetSchedule_ForTheWeek_ReturnsWeekdayItemsAndAnEmptyWeekend()
    {
        var (client, _, _, _) = await SeedAsync();

        var schedule = await client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-14&to=2026-12-20");

        var days = schedule.GetProperty("days");
        Assert.Equal(7, days.GetArrayLength());
        for (var index = 0; index < 5; index++)
        {
            var items = days[index].GetProperty("items");
            Assert.Equal(["Estudar C#", "Trabalhar"], items.EnumerateArray().Select(i => i.GetProperty("name").GetString()));
            Assert.Equal("Rotina A", days[index].GetProperty("routine").GetProperty("name").GetString());
        }

        Assert.Equal(0, days[5].GetProperty("items").GetArrayLength());
        Assert.Equal(0, days[6].GetProperty("items").GetArrayLength());
        Assert.Equal("2026-12-14", days[0].GetProperty("date").GetString());

        var study = days[0].GetProperty("items")[0];
        Assert.Equal("09:00", study.GetProperty("startTime").GetString());
        Assert.Equal("Task", study.GetProperty("kind").GetString());
        Assert.Equal("Todo", study.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, study.GetProperty("task").ValueKind);
        Assert.Equal(JsonValueKind.Null, study.GetProperty("suggestedTask").ValueKind);
        Assert.Equal(0, study.GetProperty("activities").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, study.GetProperty("occurrenceId").ValueKind);
        Assert.False(study.GetProperty("isOneOff").GetBoolean());

        var work = days[0].GetProperty("items")[1];
        Assert.Equal(
            ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"],
            work.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("title").GetString()));
        Assert.All(work.GetProperty("activities").EnumerateArray(), a => Assert.False(a.GetProperty("isDone").GetBoolean()));
    }

    [Fact]
    public async Task GetSchedule_AcrossTheEndOfTheRoutine_ReturnsNullRoutineAfterIt()
    {
        var (client, _, _, _) = await SeedAsync();

        var schedule = await client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-21&to=2026-12-27");

        var days = schedule.GetProperty("days");
        Assert.Equal(2, days[2].GetProperty("items").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, days[3].GetProperty("routine").ValueKind);
        Assert.Equal(0, days[3].GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("/schedule")]
    [InlineData("/schedule?from=2026-12-14")]
    [InlineData("/schedule?from=2026-12-20&to=2026-12-14")]
    [InlineData("/schedule?from=2026-12-01&to=2027-01-01")]
    public async Task GetSchedule_WithInvalidWindow_ReturnsBadRequestWithCode(string url)
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("schedule_invalid_window", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task GetSchedule_WithTheMaximumWindowOf31Days_Succeeds()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var schedule = await client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-01&to=2026-12-31");

        Assert.Equal(31, schedule.GetProperty("days").GetArrayLength());
    }

    [Fact]
    public async Task OccurrenceStatusAndTaskStatus_AreIndependent()
    {
        var (client, _, studyId, _) = await SeedAsync();
        var taskId = await CreateTaskAsync(client, "P2 da F2 do M2");

        var assign = await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/task", new { taskId });
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);

        var done = await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "Done" });
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        var afterOccurrence = await done.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Done", afterOccurrence.GetProperty("status").GetString());
        Assert.Equal("Todo", afterOccurrence.GetProperty("task").GetProperty("status").GetString());

        await client.PatchAsJsonAsync($"/tasks/{taskId}/status", new { status = "InProgress" });
        var friday = await GetItemAsync(client, "2026-12-18", studyId);
        Assert.Equal("Done", friday.GetProperty("status").GetString());
        Assert.Equal("InProgress", friday.GetProperty("task").GetProperty("status").GetString());
    }

    [Fact]
    public async Task ChangeStatus_WithInvalidValue_ReturnsBadRequest()
    {
        var (client, _, studyId, _) = await SeedAsync();

        var response = await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "Cancelled" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_OnADayTheItemDoesNotOccur_ReturnsNotFound()
    {
        var (client, _, studyId, _) = await SeedAsync();

        var response = await client.PatchAsJsonAsync($"/schedule/2026-12-19/items/{studyId}/status", new { status = "Done" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_OutsideTheRoutinePeriod_ReturnsNotFound()
    {
        var (client, _, studyId, _) = await SeedAsync();

        var response = await client.PatchAsJsonAsync($"/schedule/2026-12-24/items/{studyId}/status", new { status = "Done" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_Twice_ReusesTheSameOccurrence()
    {
        var (client, _, studyId, _) = await SeedAsync();

        await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "InProgress" });
        await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "Done" });

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Occurrences.CountAsync());
    }

    [Fact]
    public async Task SetTask_WithNonexistentTask_ReturnsBadRequestWithCode()
    {
        var (client, _, studyId, _) = await SeedAsync();

        var response = await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/task", new { taskId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("occurrence_task_not_found", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SetTask_OnAnActivitiesItem_ReturnsBadRequestWithCode()
    {
        var (client, _, _, workId) = await SeedAsync();
        var taskId = await CreateTaskAsync(client, "P2");

        var response = await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{workId}/task", new { taskId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("occurrence_kind_mismatch", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SetTask_WithNull_RemovesTheTaskFromTheOccurrence()
    {
        var (client, _, studyId, _) = await SeedAsync();
        var taskId = await CreateTaskAsync(client, "P2");
        await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/task", new { taskId });

        var response = await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/task", new { taskId = (Guid?)null });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, body.GetProperty("task").ValueKind);
    }

    [Fact]
    public async Task Suggestion_OnWednesday_PointsToTuesdaysTaskUntilItIsDone()
    {
        var (client, _, studyId, _) = await SeedAsync();
        var taskId = await CreateTaskAsync(client, "P2 da F2 do M2");
        await client.PutAsJsonAsync($"/schedule/2026-12-15/items/{studyId}/task", new { taskId });

        var before = await GetItemAsync(client, "2026-12-16", studyId);
        Assert.Equal(taskId, before.GetProperty("suggestedTask").GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, before.GetProperty("task").ValueKind);

        await client.PatchAsJsonAsync($"/tasks/{taskId}/status", new { status = "Done" });

        var after = await GetItemAsync(client, "2026-12-16", studyId);
        Assert.Equal(JsonValueKind.Null, after.GetProperty("suggestedTask").ValueKind);
    }

    [Fact]
    public async Task Suggestion_AcrossWeeks_UsesTheLatestOccurrenceBeforeTheWindow()
    {
        var (client, _, studyId, _) = await SeedAsync();
        var taskId = await CreateTaskAsync(client, "P2 da F2 do M2");
        await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/task", new { taskId });

        var monday = await GetItemAsync(client, "2026-12-21", studyId);

        Assert.Equal(taskId, monday.GetProperty("suggestedTask").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task DeleteTask_ClearsTheTaskIdOnTheOccurrencesWithoutDeletingThem()
    {
        var (client, _, studyId, _) = await SeedAsync();
        var taskId = await CreateTaskAsync(client, "P2");
        await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/task", new { taskId });
        await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "Done" });

        var response = await client.DeleteAsync($"/tasks/{taskId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var friday = await GetItemAsync(client, "2026-12-18", studyId);
        Assert.Equal(JsonValueKind.Null, friday.GetProperty("task").ValueKind);
        Assert.Equal("Done", friday.GetProperty("status").GetString());
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var occurrence = await db.Occurrences.SingleAsync();
        Assert.Null(occurrence.TaskId);
    }

    [Fact]
    public async Task MarkingAnActivity_ByTheTemplateId_CreatesTheOccurrenceOnDemand()
    {
        var (client, routineId, _, workId) = await SeedAsync();
        var templates = (await client.GetFromJsonAsync<JsonElement>($"/routines/{routineId}"))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == workId)
            .GetProperty("activities");
        var templateId = templates[1].GetProperty("id").GetGuid();

        var response = await client.PatchAsJsonAsync(
            $"/schedule/2026-12-18/items/{workId}/activities/{templateId}", new { isDone = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal([false, true, false], item.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("isDone").GetBoolean()));
        Assert.NotEqual(JsonValueKind.Null, item.GetProperty("occurrenceId").ValueKind);
    }

    [Fact]
    public async Task ChangingTheTemplateLater_DoesNotAlterAnExistingOccurrence()
    {
        var (client, routineId, _, workId) = await SeedAsync();
        var item = (await client.GetFromJsonAsync<JsonElement>($"/routines/{routineId}"))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == workId);
        var firstTemplate = item.GetProperty("activities")[0].GetProperty("id").GetGuid();
        await client.PatchAsJsonAsync($"/schedule/2026-12-14/items/{workId}/activities/{firstTemplate}", new { isDone = true });

        await client.PutAsJsonAsync($"/routine-items/{workId}", new
        {
            name = "Trabalhar",
            startTime = "10:00",
            endTime = "18:00",
            days = WeekdayNames,
            kind = "Activities",
            activities = ReplacementActivities,
        });

        var schedule = await client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-14&to=2026-12-15");
        var monday = schedule.GetProperty("days")[0].GetProperty("items")[1].GetProperty("activities");
        var tuesday = schedule.GetProperty("days")[1].GetProperty("items")[1].GetProperty("activities");
        Assert.Equal(3, monday.GetArrayLength());
        Assert.True(monday[0].GetProperty("isDone").GetBoolean());
        Assert.Equal(["Reunião de equipe"], tuesday.EnumerateArray().Select(a => a.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task AddActivity_AddsAnExtraActivityToThatDayOnly()
    {
        var (client, _, _, workId) = await SeedAsync();

        var response = await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{workId}/activities", new { title = "Revisar PR" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, item.GetProperty("activities").GetArrayLength());
        var thursday = await GetItemAsync(client, "2026-12-17", workId);
        Assert.Equal(3, thursday.GetProperty("activities").GetArrayLength());
    }

    [Fact]
    public async Task AddActivity_OnATaskItem_AddsAnExtraActivityToThatDayOnly()
    {
        var (client, _, studyId, _) = await SeedAsync();

        var response = await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/activities", new { title = "Ligar para o banco" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<JsonElement>();
        var activity = Assert.Single(item.GetProperty("activities").EnumerateArray());
        Assert.True(activity.GetProperty("isExtra").GetBoolean());
        var thursday = await GetItemAsync(client, "2026-12-17", studyId);
        Assert.Equal(0, thursday.GetProperty("activities").GetArrayLength());
    }

    [Fact]
    public async Task AddActivity_WithEmptyTitle_ReturnsBadRequest()
    {
        var (client, _, _, workId) = await SeedAsync();

        var response = await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{workId}/activities", new { title = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Activities_BeforeTheOccurrenceExists_UseTheTemplateIdAndAreNotExtra()
    {
        var (client, routineId, _, workId) = await SeedAsync();
        var templateIds = (await client.GetFromJsonAsync<JsonElement>($"/routines/{routineId}"))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == workId)
            .GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("id").GetGuid()).ToList();

        var before = await GetItemAsync(client, "2026-12-18", workId);
        Assert.Equal(JsonValueKind.Null, before.GetProperty("occurrenceId").ValueKind);
        Assert.Equal(templateIds, before.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("id").GetGuid()));
        Assert.All(before.GetProperty("activities").EnumerateArray(), a => Assert.False(a.GetProperty("isExtra").GetBoolean()));

        var added = await (await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{workId}/activities", new { title = "Revisar PR" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            [false, false, false, true],
            added.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("isExtra").GetBoolean()));
    }

    [Fact]
    public async Task OneOffItem_AcceptsItsOccurrenceIdOnEveryScheduleRoute()
    {
        var (client, _, _, _) = await SeedAsync();
        var withActivities = Occurrence.OneOff(
            new DateOnly(2026, 12, 18), "Mercado", new TimeOnly(19, 0), new TimeOnly(20, 0), RoutineItemKind.Activities, ["Leite", "Pão"], null);
        var withTask = Occurrence.OneOff(
            new DateOnly(2026, 12, 18), "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        using (var scope = _fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Occurrences.AddRange(withActivities, withTask);
            await db.SaveChangesAsync();
        }

        var taskId = await CreateTaskAsync(client, "Marcar retorno");
        var taskResponse = await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{withTask.Id}/task", new { taskId });
        Assert.Equal(HttpStatusCode.OK, taskResponse.StatusCode);
        Assert.Equal(taskId, (await taskResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("task").GetProperty("id").GetGuid());

        var kindMismatch = await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{withActivities.Id}/task", new { taskId });
        Assert.Equal(HttpStatusCode.BadRequest, kindMismatch.StatusCode);

        var statusResponse = await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{withActivities.Id}/status", new { status = "InProgress" });
        Assert.Equal("InProgress", (await statusResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        var added = await (await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{withActivities.Id}/activities", new { title = "Ovos" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var activities = added.GetProperty("activities");
        Assert.Equal(3, activities.GetArrayLength());
        Assert.Equal([true, true, true], activities.EnumerateArray().Select(a => a.GetProperty("isExtra").GetBoolean()));
        Assert.Equal(withActivities.Id, added.GetProperty("itemId").GetGuid());
        Assert.Equal(withActivities.Id, added.GetProperty("occurrenceId").GetGuid());

        var firstId = activities[0].GetProperty("id").GetGuid();
        var marked = await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{withActivities.Id}/activities/{firstId}", new { isDone = true });
        Assert.Equal(HttpStatusCode.OK, marked.StatusCode);

        var extraId = activities[2].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/occurrences/{withActivities.Id}/activities/{extraId}")).StatusCode);

        var otherDay = await client.PatchAsJsonAsync($"/schedule/2026-12-17/items/{withActivities.Id}/status", new { status = "Done" });
        Assert.Equal(HttpStatusCode.NotFound, otherDay.StatusCode);
    }

    [Fact]
    public async Task Routines_ReportTheOccurrenceCountOfTheirItems()
    {
        var (client, routineId, studyId, workId) = await SeedAsync();
        await client.PatchAsJsonAsync($"/schedule/2026-12-17/items/{studyId}/status", new { status = "Done" });
        await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "Done" });
        await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{workId}/activities", new { title = "Revisar PR" });
        var empty = await (await client.PostAsJsonAsync("/routines", new { name = "Rotina B", startDate = "2026-12-24" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, empty.GetProperty("occurrenceCount").GetInt32());

        var list = await client.GetFromJsonAsync<JsonElement>("/routines");
        var counts = list.EnumerateArray().ToDictionary(r => r.GetProperty("name").GetString()!, r => r.GetProperty("occurrenceCount").GetInt32());
        Assert.Equal(3, counts["Rotina A"]);
        Assert.Equal(0, counts["Rotina B"]);

        var detail = await client.GetFromJsonAsync<JsonElement>($"/routines/{routineId}");
        Assert.Equal(3, detail.GetProperty("occurrenceCount").GetInt32());
        var updated = await client.PutAsJsonAsync($"/routines/{routineId}", new { name = "Rotina A", startDate = "2026-12-14", endDate = "2026-12-23" });
        Assert.Equal(3, (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("occurrenceCount").GetInt32());
    }

    [Fact]
    public async Task RemoveActivity_RemovesItFromTheOccurrenceOnly()
    {
        var (client, _, _, workId) = await SeedAsync();
        var created = await (await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{workId}/activities", new { title = "Revisar PR" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var occurrenceId = created.GetProperty("occurrenceId").GetGuid();
        var extraId = created.GetProperty("activities")[3].GetProperty("id").GetGuid();

        var response = await client.DeleteAsync($"/occurrences/{occurrenceId}/activities/{extraId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var friday = await GetItemAsync(client, "2026-12-18", workId);
        Assert.Equal(3, friday.GetProperty("activities").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/occurrences/{occurrenceId}/activities/{extraId}")).StatusCode);
    }

    [Fact]
    public async Task OneOffItem_AppearsInTheDayAndAcceptsStatusByItsOccurrenceId()
    {
        var (client, _, _, _) = await SeedAsync();
        var oneOff = Occurrence.OneOff(new DateOnly(2026, 12, 18), "Dentista", new TimeOnly(8, 0), new TimeOnly(8, 45), RoutineItemKind.Task, [], null);
        using (var scope = _fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Occurrences.Add(oneOff);
            await db.SaveChangesAsync();
        }

        var schedule = await client.GetFromJsonAsync<JsonElement>("/schedule?from=2026-12-18&to=2026-12-18");
        var items = schedule.GetProperty("days")[0].GetProperty("items");

        Assert.Equal(["Dentista", "Estudar C#", "Trabalhar"], items.EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        Assert.True(items[0].GetProperty("isOneOff").GetBoolean());
        Assert.Equal(oneOff.Id, items[0].GetProperty("itemId").GetGuid());

        var response = await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{oneOff.Id}/status", new { status = "Done" });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Done", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task DeleteRoutineItem_RemovesItsOccurrencesAndTheirActivities()
    {
        var (client, _, studyId, workId) = await SeedAsync();
        await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "Done" });
        await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{workId}/activities", new { title = "Extra" });

        await client.DeleteAsync($"/routine-items/{workId}");

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Occurrences.CountAsync());
        Assert.Equal(0, await db.OccurrenceActivities.CountAsync());
    }

    [Fact]
    public async Task DeleteRoutine_RemovesItsOccurrences()
    {
        var (client, routineId, studyId, workId) = await SeedAsync();
        await client.PatchAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/status", new { status = "Done" });
        await client.PostAsJsonAsync($"/schedule/2026-12-18/items/{workId}/activities", new { title = "Extra" });

        await client.DeleteAsync($"/routines/{routineId}");

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Occurrences.CountAsync());
        Assert.Equal(0, await db.OccurrenceActivities.CountAsync());
    }

    [Fact]
    public async Task DeleteNote_DoesNotAffectTheOccurrenceOfALinkedTask()
    {
        var (client, _, studyId, _) = await SeedAsync();
        var note = await (await client.PostAsJsonAsync("/notes", new
        {
            title = "Nota da P2",
            content = "conteúdo",
            folderId = (Guid?)null,
            tags = Array.Empty<string>(),
        })).Content.ReadFromJsonAsync<JsonElement>();
        var noteId = note.GetProperty("id").GetGuid();
        var task = await (await client.PostAsJsonAsync("/tasks", new { title = "P2", noteId })).Content.ReadFromJsonAsync<JsonElement>();
        var taskId = task.GetProperty("id").GetGuid();
        await client.PutAsJsonAsync($"/schedule/2026-12-18/items/{studyId}/task", new { taskId });

        await client.DeleteAsync($"/notes/{noteId}");

        var friday = await GetItemAsync(client, "2026-12-18", studyId);
        Assert.Equal(taskId, friday.GetProperty("task").GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, friday.GetProperty("task").GetProperty("noteId").ValueKind);
    }

    [Fact]
    public async Task Database_RejectsTwoOccurrencesOfTheSameItemOnTheSameDate()
    {
        var (_, _, studyId, _) = await SeedAsync();
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var item = await db.RoutineItems.SingleAsync(i => i.Id == studyId);
        db.Occurrences.Add(Occurrence.ForItem(item, new DateOnly(2026, 12, 18)));
        db.Occurrences.Add(Occurrence.ForItem(item, new DateOnly(2026, 12, 18)));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_RejectsAnOccurrenceWithoutItemAndWithoutOneOffData()
    {
        await SeedAsync();
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var id = Guid.NewGuid();

        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlAsync(
            $"INSERT INTO \"Occurrences\" (\"Id\", \"Date\", \"IsCancelled\", \"Status\") VALUES ({id}, DATE '2026-12-18', false, 'Todo')"));
    }

    [Fact]
    public async Task Schedule_WithoutToken_ReturnsUnauthorized()
    {
        var client = _fixture.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/schedule?from=2026-12-14&to=2026-12-20")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/occurrences/{Guid.NewGuid()}/activities/{Guid.NewGuid()}")).StatusCode);
    }

    private async Task<(HttpClient Client, Guid RoutineId, Guid StudyId, Guid WorkId)> SeedAsync()
    {
        await DatabaseReset.ClearScheduleAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var routine = await (await client.PostAsJsonAsync("/routines", new { name = "Rotina A", startDate = "2026-12-14", endDate = "2026-12-23" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var routineId = routine.GetProperty("id").GetGuid();

        var study = await (await client.PostAsJsonAsync($"/routines/{routineId}/items", new
        {
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
            days = WeekdayNames,
            kind = "Task",
        })).Content.ReadFromJsonAsync<JsonElement>();

        var work = await (await client.PostAsJsonAsync($"/routines/{routineId}/items", new
        {
            name = "Trabalhar",
            startTime = "10:00",
            endTime = "18:00",
            days = WeekdayNames,
            kind = "Activities",
            activities = WorkActivities,
        })).Content.ReadFromJsonAsync<JsonElement>();

        return (client, routineId, study.GetProperty("id").GetGuid(), work.GetProperty("id").GetGuid());
    }

    private static async Task<Guid> CreateTaskAsync(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync("/tasks", new { title });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> GetItemAsync(HttpClient client, string date, Guid itemId)
    {
        var schedule = await client.GetFromJsonAsync<JsonElement>($"/schedule?from={date}&to={date}");
        return schedule.GetProperty("days")[0].GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("itemId").GetGuid() == itemId);
    }
}
