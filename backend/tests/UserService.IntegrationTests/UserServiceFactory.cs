using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using UserService.Infrastructure.Data;

namespace UserService.IntegrationTests;

/// <summary>Runs the real API on an in-memory SQLite database, so the tests need no SQL Server.</summary>
public class UserServiceFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "Admin-Pass-1";
    private const string Key = "test-only-key-that-is-at-least-32-characters";
    private readonly DbConnection _connection = new SqliteConnection("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", Key);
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

    public static string TokenWithRole(string role) => new JwtSecurityTokenHandler().WriteToken(
        new JwtSecurityToken("TaskManagement", "TaskManagement", [new Claim("sub", "0"), new Claim("Role", role)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)));

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
