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

    public static async Task ClearScheduleAsync(ApiFixture fixture)
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Occurrences.ExecuteDeleteAsync();
        await db.Routines.ExecuteDeleteAsync();
        await db.Tasks.ExecuteDeleteAsync();
    }
}
