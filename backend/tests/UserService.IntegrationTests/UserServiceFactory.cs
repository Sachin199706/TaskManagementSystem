using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UserService.Infrastructure.Data;

namespace UserService.IntegrationTests;

/// <summary>Runs the real API on an in-memory SQLite database, so the tests need no SQL Server.</summary>
public class UserServiceFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "Admin-Pass-1";
    private readonly DbConnection _connection = new SqliteConnection("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", "test-only-key-that-is-at-least-32-characters");
        builder.UseSetting("SeedAdmin:Password", AdminPassword);
        builder.ConfigureServices(services =>
        {
            _connection.Open();
            services.RemoveAll<DbContextOptions<UserDbContext>>();
            services.AddDbContext<UserDbContext>(o => o.UseSqlite(_connection));
        });
    }

    public async Task InitialiseAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<UserDbContext>().Database.EnsureCreatedAsync();
        await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
