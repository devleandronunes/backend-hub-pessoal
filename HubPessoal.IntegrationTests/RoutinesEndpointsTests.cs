using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HubPessoal.Domain.Entities;
using HubPessoal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HubPessoal.IntegrationTests;

public class RoutinesEndpointsTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public RoutinesEndpointsTests(ApiFixture fixture) => _fixture = fixture;

    private static readonly string[] WeekdayNames = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];
    private static readonly string[] ShuffledWeekdayNames = ["Friday", "Monday", "Wednesday", "Tuesday", "Thursday"];
    private static readonly string[] MondayOnly = ["Monday"];
    private static readonly string[] MondayAndTuesday = ["Monday", "Tuesday"];
    private static readonly string[] ReadingActivity = ["Ler capítulo"];
    private static readonly string[] ReorderedActivities = ["Preencher timesheet", "Ler e-mail"];
    private static readonly string[] WorkActivities = ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"];

    [Fact]
    public async Task CreateRoutines_ThenAThirdThatOverlaps_ReturnsRoutineOverlap()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        await CreateRoutineAsync(client, "Rotina B", "2026-12-24", null);

        var response = await client.PostAsJsonAsync("/routines", new { name = "Rotina C", startDate = "2026-12-20", endDate = "2026-12-26" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_overlap", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateRoutine_StartingTheDayAfterAnotherEnds_Succeeds()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PostAsJsonAsync("/routines", new { name = "Rotina B", startDate = "2026-12-24" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, body.GetProperty("endDate").ValueKind);
    }

    [Fact]
    public async Task CreateRoutine_AfterAnOpenEndedOne_ReturnsRoutineOverlap()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await CreateRoutineAsync(client, "Rotina A", "2026-12-14", null);

        var response = await client.PostAsJsonAsync("/routines", new { name = "Rotina B", startDate = "2027-06-01", endDate = "2027-06-30" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_overlap", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateRoutine_WithEndBeforeStart_ReturnsInvalidPeriodCode()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var response = await client.PostAsJsonAsync("/routines", new { name = "Rotina A", startDate = "2026-12-23", endDate = "2026-12-14" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_invalid_period", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateRoutine_WithEmptyName_ReturnsBadRequest()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var response = await client.PostAsJsonAsync("/routines", new { name = "", startDate = "2026-12-14" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListRoutines_ReturnsTheMostRecentFirstWithTheItemCount()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineA = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        await CreateRoutineAsync(client, "Rotina B", "2026-12-24", null);
        await PostItemAsync(client, routineA, StudyItem());

        var routines = await client.GetFromJsonAsync<JsonElement>("/routines");

        Assert.Equal(2, routines.GetArrayLength());
        Assert.Equal("Rotina B", routines[0].GetProperty("name").GetString());
        Assert.Equal(0, routines[0].GetProperty("itemCount").GetInt32());
        Assert.Equal("Rotina A", routines[1].GetProperty("name").GetString());
        Assert.Equal(1, routines[1].GetProperty("itemCount").GetInt32());
    }

    [Fact]
    public async Task UpdateRoutine_KeepingItsOwnPeriod_DoesNotCountAsOverlap()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PutAsJsonAsync($"/routines/{routineId}", new { name = "Rotina A renomeada", startDate = "2026-12-14", endDate = "2026-12-23" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Rotina A renomeada", body.GetProperty("name").GetString());
    }

    [Fact]
    public async Task UpdateRoutine_ExtendingIntoTheNextOne_ReturnsRoutineOverlap()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineA = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        await CreateRoutineAsync(client, "Rotina B", "2026-12-24", null);

        var response = await client.PutAsJsonAsync($"/routines/{routineA}", new { name = "Rotina A", startDate = "2026-12-14", endDate = "2026-12-25" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_overlap", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateItem_MondayToFriday_ReturnsDaysInWeekOrderAndTimesAsHoursAndMinutes()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PostAsJsonAsync($"/routines/{routineId}/items", new
        {
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
            days = ShuffledWeekdayNames,
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("09:00", item.GetProperty("startTime").GetString());
        Assert.Equal("10:00", item.GetProperty("endTime").GetString());
        Assert.Equal("Task", item.GetProperty("kind").GetString());
        Assert.Equal(
            ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"],
            item.GetProperty("days").EnumerateArray().Select(d => d.GetString()));
    }

    [Fact]
    public async Task CreateItem_AcceptsTimesWithSeconds()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PostAsJsonAsync($"/routines/{routineId}/items", new
        {
            name = "Estudar C#",
            startTime = "09:00:00",
            endTime = "10:30:00",
            days = MondayOnly,
            kind = "task",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("10:30", item.GetProperty("endTime").GetString());
    }

    [Fact]
    public async Task CreateItem_WithActivities_StoresThemInOrder()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var item = await PostItemAsync(client, routineId, WorkItem());

        var detail = await client.GetFromJsonAsync<JsonElement>($"/routines/{routineId}");
        var activities = detail.GetProperty("items")[0].GetProperty("activities");
        Assert.Equal(item, detail.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(
            ["Ler e-mail", "Fazer treinamento", "Preencher timesheet"],
            activities.EnumerateArray().Select(a => a.GetProperty("title").GetString()));
        Assert.Equal([0, 1, 2], activities.EnumerateArray().Select(a => a.GetProperty("position").GetInt32()));
    }

    [Fact]
    public async Task CreateItem_OfTaskKindWithActivities_ReturnsBadRequestWithCode()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PostAsJsonAsync($"/routines/{routineId}/items", new
        {
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
            days = MondayOnly,
            kind = "Task",
            activities = ReadingActivity,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_item_task_with_activities", problem.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("10:00", "09:00", "Monday", "Task", "routine_item_invalid_time_range")]
    [InlineData("09:00", "09:00", "Monday", "Task", "routine_item_invalid_time_range")]
    [InlineData("09:00", "10:00", "Segunda", "Task", "routine_item_invalid_day")]
    [InlineData("09:00", "10:00", "1", "Task", "routine_item_invalid_day")]
    [InlineData("09:00", "10:00", "Monday", "Habit", "routine_item_invalid_kind")]
    public async Task CreateItem_WithInvalidFields_ReturnsTheSpecificCode(
        string startTime, string endTime, string day, string kind, string expectedCode)
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PostAsJsonAsync($"/routines/{routineId}/items", new
        {
            name = "Estudar C#",
            startTime,
            endTime,
            days = new[] { day },
            kind,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expectedCode, problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateItem_WithoutDays_ReturnsDaysRequiredCode()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PostAsJsonAsync($"/routines/{routineId}/items", new
        {
            name = "Estudar C#",
            startTime = "09:00",
            endTime = "10:00",
            days = Array.Empty<string>(),
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_item_days_required", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateItem_InNonexistentRoutine_ReturnsNotFound()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var response = await client.PostAsJsonAsync($"/routines/{Guid.NewGuid()}/items", StudyItem());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateItem_ReplacesTheActivityTemplates()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        var itemId = await PostItemAsync(client, routineId, WorkItem());

        var response = await client.PutAsJsonAsync($"/routine-items/{itemId}", new
        {
            name = "Trabalhar",
            startTime = "10:00",
            endTime = "17:00",
            days = MondayAndTuesday,
            kind = "Activities",
            activities = ReorderedActivities,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("17:00", item.GetProperty("endTime").GetString());
        Assert.Equal(
            ["Preencher timesheet", "Ler e-mail"],
            item.GetProperty("activities").EnumerateArray().Select(a => a.GetProperty("title").GetString()));

        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.ActivityTemplates.CountAsync(a => a.RoutineItemId == itemId));
    }

    [Fact]
    public async Task UpdateItem_ChangingToTaskKind_RemovesTheTemplates()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        var itemId = await PostItemAsync(client, routineId, WorkItem());

        var response = await client.PutAsJsonAsync($"/routine-items/{itemId}", new
        {
            name = "Trabalhar",
            startTime = "10:00",
            endTime = "18:00",
            days = MondayOnly,
            kind = "Task",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.ActivityTemplates.CountAsync(a => a.RoutineItemId == itemId));
    }

    [Fact]
    public async Task UpdateItem_WithNonexistentItem_ReturnsNotFound()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var response = await client.PutAsJsonAsync($"/routine-items/{Guid.NewGuid()}", StudyItem());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DuplicateRoutine_CopiesItemsAndActivityTemplates()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineA = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        await PostItemAsync(client, routineA, StudyItem());
        await PostItemAsync(client, routineA, WorkItem());

        var response = await client.PostAsJsonAsync($"/routines/{routineA}/duplicate", new { name = "Rotina B", startDate = "2026-12-24" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var copy = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Rotina B", copy.GetProperty("name").GetString());
        var items = copy.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        var work = items.EnumerateArray().Single(i => i.GetProperty("name").GetString() == "Trabalhar");
        Assert.Equal(3, work.GetProperty("activities").GetArrayLength());

        var original = await client.GetFromJsonAsync<JsonElement>($"/routines/{routineA}");
        Assert.Equal(2, original.GetProperty("items").GetArrayLength());
        Assert.NotEqual(
            original.GetProperty("items")[0].GetProperty("id").GetGuid(),
            items[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task DuplicateRoutine_IntoAnOccupiedPeriod_ReturnsRoutineOverlap()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineA = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");

        var response = await client.PostAsJsonAsync($"/routines/{routineA}/duplicate", new { name = "Rotina B", startDate = "2026-12-20" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("routine_overlap", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task DeleteRoutine_RemovesItsItemsAndActivityTemplates()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        await PostItemAsync(client, routineId, StudyItem());
        await PostItemAsync(client, routineId, WorkItem());

        var response = await client.DeleteAsync($"/routines/{routineId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.RoutineItems.CountAsync());
        Assert.Equal(0, await db.ActivityTemplates.CountAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/routines/{routineId}")).StatusCode);
    }

    [Fact]
    public async Task DeleteItem_RemovesItsActivityTemplatesAndKeepsTheRoutine()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var routineId = await CreateRoutineAsync(client, "Rotina A", "2026-12-14", "2026-12-23");
        var itemId = await PostItemAsync(client, routineId, WorkItem());

        var response = await client.DeleteAsync($"/routine-items/{itemId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var routine = await client.GetFromJsonAsync<JsonElement>($"/routines/{routineId}");
        Assert.Equal(0, routine.GetProperty("items").GetArrayLength());
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.ActivityTemplates.CountAsync());
    }

    [Fact]
    public async Task Database_RejectsAnItemWhoseEndIsNotAfterTheStart()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var routine = new Routine("Rotina A", new DateOnly(2026, 12, 14), null);
        routine.Items.Add(new RoutineItem(
            routine.Id, "Inválido", new TimeOnly(10, 0), new TimeOnly(9, 0), DaysOfWeekMask.Weekdays, RoutineItemKind.Task, []));
        db.Routines.Add(routine);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_RejectsAnItemWithAnEmptyDaysMask()
    {
        await DatabaseReset.ClearRoutinesAsync(_fixture);
        using var scope = _fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var routine = new Routine("Rotina A", new DateOnly(2026, 12, 14), null);
        routine.Items.Add(new RoutineItem(
            routine.Id, "Sem dias", new TimeOnly(9, 0), new TimeOnly(10, 0), DaysOfWeekMask.None, RoutineItemKind.Task, []));
        db.Routines.Add(routine);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Routines_WithoutToken_ReturnUnauthorized()
    {
        var client = _fixture.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/routines")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"/routine-items/{Guid.NewGuid()}", StudyItem())).StatusCode);
    }

    private static object StudyItem() => new
    {
        name = "Estudar C#",
        startTime = "09:00",
        endTime = "10:00",
        days = WeekdayNames,
        kind = "Task",
    };

    private static object WorkItem() => new
    {
        name = "Trabalhar",
        startTime = "10:00",
        endTime = "18:00",
        days = WeekdayNames,
        kind = "Activities",
        activities = WorkActivities,
    };

    private static async Task<Guid> CreateRoutineAsync(HttpClient client, string name, string startDate, string? endDate)
    {
        var response = await client.PostAsJsonAsync("/routines", new { name, startDate, endDate });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> PostItemAsync(HttpClient client, Guid routineId, object item)
    {
        var response = await client.PostAsJsonAsync($"/routines/{routineId}/items", item);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }
}
