using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace HubPessoal.IntegrationTests;

public class ValidationLanguageTests : IClassFixture<ApiFixture>
{
    private readonly ApiFixture _fixture;

    public ValidationLanguageTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CreateNote_OnAServerWithAnotherCulture_ReturnsPortugueseValidationMessages()
    {
        // Precisa vir antes de criar o client, senão a cultura do teste não chega ao servidor.
        _fixture.Server.PreserveExecutionContext = true;
        var client = await TestClientFactory.CreateAuthorizedClientAsync(_fixture);
        CultureInfo.CurrentUICulture = new CultureInfo("en-US");

        var response = await client.PostAsJsonAsync("/notes", new { title = "", content = "corpo" });

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var message = problem.GetProperty("errors").GetProperty("Title")[0].GetString();
        Assert.Equal("'Title' deve ser informado.", message);
    }
}
