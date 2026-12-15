using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HubPessoal.Api.Contracts.Sync;
using HubPessoal.Application.Models;

namespace HubPessoal.IntegrationTests;

public class SyncFreshWorkspaceTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public SyncFreshWorkspaceTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Apply_AfterWorkspaceIsRecreated_KeepsExternalCommitsAndImportsThem()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await SyncSteps.CreateNoteAsync(client, "Plano", "linha original");
        await SyncSteps.SyncAsync(client);

        await SyncSteps.CommitOutsideTheHubAsync(_fixture, async notes =>
        {
            await File.AppendAllTextAsync(Path.Combine(notes, "Plano.md"), "linha externa\n");
            await File.WriteAllTextAsync(Path.Combine(notes, "Externa.md"), "criada fora do hub\n");
        });
        _fixture.DiscardApiWorkspace();

        var plan = await SyncSteps.SyncAsync(client);

        Assert.Equal(nameof(SyncState.RemoteChanges), plan.State);
        Assert.False(plan.WillPush);
        Assert.Contains("linha externa", await SyncSteps.ReadRemoteNoteAsync(_fixture, "Plano.md"));
        Assert.NotNull(await SyncSteps.ReadRemoteNoteAsync(_fixture, "Externa.md"));

        var tree = await client.GetFromJsonAsync<List<Dictionary<string, object>>>("/notes/tree");
        Assert.Contains(tree!, n => n["name"].ToString() == "Externa");

        await SyncSteps.CommitOutsideTheHubAsync(
            _fixture,
            notes => File.AppendAllTextAsync(Path.Combine(notes, "Plano.md"), "segunda linha externa\n"));
        _fixture.DiscardApiWorkspace();

        await SyncSteps.SyncAsync(client);

        Assert.Contains("segunda linha externa", await SyncSteps.ReadRemoteNoteAsync(_fixture, "Plano.md"));
    }
}

public class SyncFreshWorkspaceDivergedTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public SyncFreshWorkspaceDivergedTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Apply_WithHubAndExternalChangesOnAFreshWorkspace_KeepsBoth()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await SyncSteps.CreateNoteAsync(client, "Base", "conteúdo");
        await SyncSteps.SyncAsync(client);

        await SyncSteps.CommitOutsideTheHubAsync(
            _fixture,
            notes => File.WriteAllTextAsync(Path.Combine(notes, "Só remota.md"), "criada fora do hub\n"));
        await SyncSteps.CreateNoteAsync(client, "Só no hub", "conteúdo");
        _fixture.DiscardApiWorkspace();

        var plan = await SyncSteps.SyncAsync(client);

        Assert.Equal(nameof(SyncState.Diverged), plan.State);
        Assert.NotNull(await SyncSteps.ReadRemoteNoteAsync(_fixture, "Só remota.md"));
        Assert.NotNull(await SyncSteps.ReadRemoteNoteAsync(_fixture, "Só no hub.md"));
    }
}

public class SyncUnimportedHeadTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public SyncUnimportedHeadTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Apply_WhenWorkspaceHeadWasNeverImported_KeepsExternalCommits()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await SyncSteps.CreateNoteAsync(client, "Plano", "linha original");
        await SyncSteps.SyncAsync(client);

        await SyncSteps.CommitOutsideTheHubAsync(
            _fixture,
            notes => File.AppendAllTextAsync(Path.Combine(notes, "Plano.md"), "linha externa\n"));
        await _fixture.AdvanceApiWorkspaceWithoutImportingAsync();

        var plan = await SyncSteps.SyncAsync(client);

        Assert.Equal(nameof(SyncState.RemoteChanges), plan.State);
        Assert.Contains("linha externa", await SyncSteps.ReadRemoteNoteAsync(_fixture, "Plano.md"));
    }
}

public class SyncUnimportedHeadBehindRemoteTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public SyncUnimportedHeadBehindRemoteTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Apply_WithNewerCommitsOnTopOfAnUnimportedHead_KeepsAllExternalCommits()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await SyncSteps.CreateNoteAsync(client, "Plano", "linha original");
        await SyncSteps.SyncAsync(client);

        await SyncSteps.CommitOutsideTheHubAsync(
            _fixture,
            notes => File.AppendAllTextAsync(Path.Combine(notes, "Plano.md"), "linha externa\n"));
        await _fixture.AdvanceApiWorkspaceWithoutImportingAsync();
        await SyncSteps.CommitOutsideTheHubAsync(
            _fixture,
            notes => File.WriteAllTextAsync(Path.Combine(notes, "Posterior.md"), "criada fora do hub\n"));

        var plan = await SyncSteps.SyncAsync(client);

        Assert.Equal(nameof(SyncState.RemoteChanges), plan.State);
        Assert.Contains("linha externa", await SyncSteps.ReadRemoteNoteAsync(_fixture, "Plano.md"));
        Assert.NotNull(await SyncSteps.ReadRemoteNoteAsync(_fixture, "Posterior.md"));
    }
}

public class SyncFreshWorkspaceConflictTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public SyncFreshWorkspaceConflictTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Apply_WhenHubAndRepositoryDisagree_ReturnsConflictAndLeavesRepositoryUntouched()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await SyncSteps.CreateNoteAsync(client, "Base", "conteúdo");
        await SyncSteps.SyncAsync(client);

        await SyncSteps.CommitOutsideTheHubAsync(
            _fixture,
            notes => File.WriteAllTextAsync(Path.Combine(notes, "Mesma.md"), "escrita fora do hub\n"));
        await SyncSteps.CreateNoteAsync(client, "Mesma", "escrita no hub");
        _fixture.DiscardApiWorkspace();

        var preview = await SyncSteps.PreviewAsync(client);
        var apply = await client.PostAsJsonAsync("/sync/apply", new { fingerprint = preview.Fingerprint });

        Assert.Equal(HttpStatusCode.Conflict, apply.StatusCode);
        Assert.Equal("escrita fora do hub\n", await SyncSteps.ReadRemoteNoteAsync(_fixture, "Mesma.md"));
    }
}

public class SyncCollidingNamesTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public SyncCollidingNamesTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Apply_WithTitlesThatShareAFileName_KeepsBothNotesAndTheirTitles()
    {
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        await SyncSteps.CreateNoteAsync(client, "a/b", "barra");
        await SyncSteps.CreateNoteAsync(client, "a-b", "hífen");
        await SyncSteps.SyncAsync(client);

        await SyncSteps.CommitOutsideTheHubAsync(
            _fixture,
            notes => File.WriteAllTextAsync(Path.Combine(notes, "Externa.md"), "criada fora do hub\n"));
        await SyncSteps.SyncAsync(client);

        var tree = await client.GetFromJsonAsync<List<Dictionary<string, object>>>("/notes/tree");
        var names = tree!.Select(n => n["name"].ToString()).ToList();
        Assert.Contains("a/b", names);
        Assert.Contains("a-b", names);
        Assert.Equal(3, names.Count);
        Assert.Contains("barra", await SyncSteps.ReadRemoteNoteAsync(_fixture, "a-b.md"));

        await SyncSteps.SyncAsync(client);
        var plan = await SyncSteps.PreviewAsync(client);
        Assert.Equal(nameof(SyncState.Clean), plan.State);
    }
}

internal static class SyncSteps
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<SyncPlanResponse> PreviewAsync(HttpClient client)
    {
        var response = await client.PostAsync("/sync/preview", null);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<SyncPlanResponse>(JsonOptions))!;
    }

    public static async Task<SyncPlanResponse> SyncAsync(HttpClient client)
    {
        var plan = await PreviewAsync(client);
        var apply = await client.PostAsJsonAsync("/sync/apply", new { fingerprint = plan.Fingerprint });
        Assert.Equal(HttpStatusCode.OK, apply.StatusCode);

        return plan;
    }

    public static async Task CreateNoteAsync(HttpClient client, string title, string content)
    {
        var response = await client.PostAsJsonAsync("/notes", new
        {
            title,
            content,
            folderId = (Guid?)null,
            tags = Array.Empty<string>(),
        });
        response.EnsureSuccessStatusCode();
    }

    public static async Task CommitOutsideTheHubAsync(ApiFixture fixture, Func<string, Task> change)
    {
        var clonePath = await fixture.CloneRemoteAsync();

        try
        {
            await change(Path.Combine(clonePath, "notes"));
            await ApiFixture.RunGitAsync(clonePath, "add", "-A");
            await ApiFixture.RunGitAsync(
                clonePath, "-c", "user.name=external", "-c", "user.email=external@local",
                "commit", "-m", "alteração externa");
            await ApiFixture.RunGitAsync(clonePath, "push", "origin", "main");
        }
        finally
        {
            Directory.Delete(clonePath, recursive: true);
        }
    }

    public static async Task<string?> ReadRemoteNoteAsync(ApiFixture fixture, string fileName)
    {
        var clonePath = await fixture.CloneRemoteAsync();

        try
        {
            var path = Path.Combine(clonePath, "notes", fileName);

            return File.Exists(path) ? await File.ReadAllTextAsync(path) : null;
        }
        finally
        {
            Directory.Delete(clonePath, recursive: true);
        }
    }
}
