using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubPessoal.IntegrationTests;

public class TasksEndpointsTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public TasksEndpointsTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CreateTask_ThenGetIt_ReturnsTodoTask()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var createResponse = await client.PostAsJsonAsync("/tasks", new { title = "Estudar C#", description = "Capítulo 3" });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Todo", created.GetProperty("status").GetString());

        var id = created.GetProperty("id").GetGuid();
        var fetched = await client.GetFromJsonAsync<JsonElement>($"/tasks/{id}");
        Assert.Equal("Estudar C#", fetched.GetProperty("title").GetString());
    }

    [Fact]
    public async Task CreateTask_WithEmptyTitle_ReturnsBadRequest()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var response = await client.PostAsJsonAsync("/tasks", new { title = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateTask_WithNonexistentNote_ReturnsBadRequestWithCode()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);

        var response = await client.PostAsJsonAsync("/tasks", new { title = "Tarefa", noteId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("task_note_not_found", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ChangeStatus_AcceptsAnyTransition()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var created = await (await client.PostAsJsonAsync("/tasks", new { title = "Tarefa de status" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        foreach (var status in new[] { "Done", "Todo", "InProgress" })
        {
            var response = await client.PatchAsJsonAsync($"/tasks/{id}/status", new { status });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(status, body.GetProperty("status").GetString());
        }
    }

    [Fact]
    public async Task ChangeStatus_WithInvalidValue_ReturnsBadRequest()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var created = await (await client.PostAsJsonAsync("/tasks", new { title = "Tarefa inválida" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        var response = await client.PatchAsJsonAsync($"/tasks/{id}/status", new { status = "Cancelled" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteNote_ClearsTheLinkOnTheTask()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var note = await (await client.PostAsJsonAsync("/notes", new
        {
            title = "Nota vinculada",
            content = "conteúdo",
            folderId = (Guid?)null,
            tags = Array.Empty<string>(),
        })).Content.ReadFromJsonAsync<JsonElement>();
        var noteId = note.GetProperty("id").GetGuid();
        var created = await (await client.PostAsJsonAsync("/tasks", new { title = "Tarefa com nota", noteId }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var taskId = created.GetProperty("id").GetGuid();

        var deleteResponse = await client.DeleteAsync($"/notes/{noteId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var task = await client.GetFromJsonAsync<JsonElement>($"/tasks/{taskId}");
        Assert.Equal(JsonValueKind.Null, task.GetProperty("noteId").ValueKind);
    }

    [Fact]
    public async Task UpdateTask_ThenDelete_Works()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        var created = await (await client.PostAsJsonAsync("/tasks", new { title = "Antes" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        var updateResponse = await client.PutAsJsonAsync($"/tasks/{id}", new { title = "Depois", description = "Nova descrição" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var deleteResponse = await client.DeleteAsync($"/tasks/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await client.GetAsync($"/tasks/{id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Tasks_WithoutToken_ReturnUnauthorized()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync("/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
