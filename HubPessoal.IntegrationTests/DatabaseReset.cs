using HubPessoal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HubPessoal.IntegrationTests;

public static class DatabaseReset
{
    public static async Task ClearRoutinesAsync(ApiFixture fixture)
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Routines.ExecuteDeleteAsync();
    }
}
