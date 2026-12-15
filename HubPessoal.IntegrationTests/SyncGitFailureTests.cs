using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubPessoal.IntegrationTests;

public class SyncGitFailureTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public SyncGitFailureTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Apply_WhenThePushIsRejected_ReturnsTheProblemTitleInPortuguese()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await client.PostAsJsonAsync("/notes", new { title = "Nota recusada", content = "corpo" });

        var hook = Path.Combine(_fixture.GitRemotePath, "hooks", "pre-receive");
        await File.WriteAllTextAsync(hook, "#!/bin/sh\nexit 1\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var preview = await (await client.PostAsync("/sync/preview", null)).Content.ReadFromJsonAsync<JsonElement>();
        var response = await client.PostAsJsonAsync(
            "/sync/apply", new { fingerprint = preview.GetProperty("fingerprint").GetString() });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Erro interno do servidor", problem.GetProperty("title").GetString());
    }
}
