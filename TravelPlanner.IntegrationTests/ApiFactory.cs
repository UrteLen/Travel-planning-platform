using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using TravelPlanner.Data;

namespace TravelPlanner.IntegrationTests;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync()
    {
        await _db.StartAsync();

        // Program.cs reads these while it builds, so environment variables are the safest way to supply them.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", _db.GetConnectionString());
        Environment.SetEnvironmentVariable("Jwt__Key", "integration-tests-signing-key-0123456789");
        Environment.SetEnvironmentVariable("GoogleRoutes__ApiKey", string.Empty);

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TravelPlannerDbContext>().Database.MigrateAsync();
    }
    public Task StopDatabaseAsync() => _db.StopAsync();
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }
}