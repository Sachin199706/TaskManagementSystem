using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using NotificationService.API.Data;

namespace NotificationService.IntegrationTests;

/// <summary>Runs the real API with SQLite and an in-memory message bus.</summary>
public class NotificationServiceFactory : WebApplicationFactory<Program>
{
    private const string Key = "test-only-key-that-is-at-least-32-characters";
    private readonly string _database = $"DataSource=file:{Guid.NewGuid()}?mode=memory&cache=shared";
    private readonly SqliteConnection _keepAlive;

    public NotificationServiceFactory()
    {
        _keepAlive = new SqliteConnection(_database);
        _keepAlive.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", Key);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<NotificationDbContext>>();
            services.AddDbContext<NotificationDbContext>(o => o.UseSqlite(_database));
            services.AddMassTransitTestHarness();
        });
    }

    public async Task InitialiseAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.EnsureCreatedAsync();
    }

    private static string TokenFor(int userId, string role) => new JwtSecurityTokenHandler().WriteToken(
        new JwtSecurityToken("TaskManagement", "TaskManagement",
            [new Claim("sub", userId.ToString()), new Claim("Role", role)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)));

    public HttpClient ClientFor(int userId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenFor(userId, "User"));
        return client;
    }

    public HubConnection HubFor(int userId, string role = "User") => new HubConnectionBuilder()
        .WithUrl(new Uri(Server.BaseAddress, "hubs/notifications"), o =>
        {
            o.HttpMessageHandlerFactory = _ => Server.CreateHandler();
            o.AccessTokenProvider = () => Task.FromResult<string?>(TokenFor(userId, role));
        }).Build();

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _keepAlive.Dispose();
    }
}
