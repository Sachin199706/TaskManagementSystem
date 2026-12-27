using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using TaskService.Application.Common.Interfaces;
using TaskService.Infrastructure.Data;
using TaskService.Infrastructure.Search;

namespace TaskService.IntegrationTests;

/// <summary>Runs the real API on in-memory SQLite. Users 1 to 9 exist, without calling the User service.</summary>
public class TaskServiceFactory : WebApplicationFactory<Program>
{
    /// <summary>Set before the first use, to answer as the User service instead of using the made-up users.</summary>
    public HttpMessageHandler? UserService { get; init; }

    /// <summary>Set before the first use, to keep the real cache and search, whose servers never answer here.</summary>
    public bool OptionalPartsAreDown { get; init; }

    private const string Key = "test-only-key-that-is-at-least-32-characters";
    private readonly DbConnection _connection = new SqliteConnection("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", Key);
        // Addresses where nothing answers, so these always count as stopped
        builder.UseSetting("Services:UserService", "http://localhost:1");
        builder.UseSetting("Services:NotificationService", "http://localhost:1");
        builder.UseSetting("RabbitMQ:Host", "rabbitmq.invalid");
        builder.UseSetting("Redis:ConnectionString", "localhost:1");
        builder.UseSetting("Elasticsearch:Url", "http://localhost:1");
        builder.ConfigureServices(services =>
        {
            _connection.Open();
            services.RemoveAll<DbContextOptions<TaskDbContext>>();
            services.AddDbContext<TaskDbContext>(o => o.UseSqlite(_connection));
            services.AddMassTransitTestHarness();
            if (UserService is not null)
                services.ConfigureHttpClientDefaults(c => c.ConfigurePrimaryHttpMessageHandler(() => UserService));
            else
            {
                services.RemoveAll<IUserDirectory>();
                services.AddSingleton<IUserDirectory, FakeUserDirectory>();
            }
            if (!OptionalPartsAreDown)
            {
                services.RemoveAll<IDistributedCache>();
                services.AddDistributedMemoryCache();
                services.RemoveAll<ITaskTextSearch>();
                services.AddSingleton<ITaskTextSearch>(TextSearch);
                services.Remove(services.Single(s => s.ImplementationType == typeof(TaskIndexer)));
            }

            // The harness publishes in memory. The outbox sender would fail here, because it needs SQL Server.
            services.Remove(services.Single(s =>
                s.ImplementationType == typeof(BusOutboxDeliveryService<TaskDbContext>)));
        });
    }

    public async Task InitialiseAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TaskDbContext>().Database.EnsureCreatedAsync();
    }

    public HttpClient ClientFor(int userId, string role = "User")
    {
        var token = new JwtSecurityToken("TaskManagement", "TaskManagement",
            [new Claim("sub", userId.ToString()), new Claim("Role", role)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }

    public FakeTextSearch TextSearch { get; } = new();

    public class FakeTextSearch : ITaskTextSearch
    {
        public Dictionary<string, int[]> Results { get; } = [];

        public Task<IReadOnlyList<int>> FindTaskIdsAsync(string text, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<int>>(Results.GetValueOrDefault(text, []));
    }

    private class FakeUserDirectory : IUserDirectory
    {
        public Task<bool> IsActiveUserAsync(int userId, CancellationToken ct) => Task.FromResult(userId is > 0 and < 10);
    }
}
