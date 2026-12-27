using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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
    /// <summary>Set before the first use, to turn emails on.</summary>
    public StubHttp? Http { get; init; }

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
        if (Http is not null)
        {
            builder.UseSetting("SendGrid:ApiKey", "test-key");
            builder.UseSetting("SendGrid:From", "tasks@example.com");
        }
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<NotificationDbContext>>();
            services.AddDbContext<NotificationDbContext>(o => o.UseSqlite(_database));
            // The default gives up after about a second of silence, which a slow start can exceed
            services.AddMassTransitTestHarness(bus =>
                bus.SetTestTimeouts(testInactivityTimeout: TimeSpan.FromSeconds(15)));
            if (Http is not null)
                services.ConfigureHttpClientDefaults(c => c.ConfigurePrimaryHttpMessageHandler(() => Http));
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

/// <summary>Stands in for the User service, where user 4 is deactivated, and for SendGrid.</summary>
public class StubHttp : HttpMessageHandler
{
    public ConcurrentQueue<string> Emails { get; } = [];
    public HttpStatusCode SendGridAnswer { get; set; } = HttpStatusCode.Accepted;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/v3/mail/send")
        {
            Emails.Enqueue(await request.Content!.ReadAsStringAsync(ct));
            return new HttpResponseMessage(SendGridAnswer) { Content = new StringContent("") };
        }

        var token = new JwtSecurityTokenHandler().ReadJwtToken(request.Headers.Authorization!.Parameter);
        if (token.Claims.Single(c => c.Type == "Role").Value != "Service")
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        var id = path.Split('/')[3];
        return id == "4"
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage { Content = JsonContent.Create(new { email = $"user{id}@example.com", displayName = $"User <{id}>" }) };
    }

    // The client factory would otherwise dispose the shared stub
    protected override void Dispose(bool disposing) { }
}
