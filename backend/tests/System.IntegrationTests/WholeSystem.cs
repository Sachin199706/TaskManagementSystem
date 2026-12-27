extern alias NotificationApi;
extern alias TaskApi;
extern alias UserApi;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NotificationApi::NotificationService.API.Data;
using TaskService.Infrastructure.Data;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using UserService.Infrastructure.Data;

namespace WholeSystem.IntegrationTests;

/// <summary>
/// Runs the three services together on a real SQL Server, RabbitMQ, Redis and Elasticsearch, each in a container
/// of its own on a free port.
/// </summary>
public class WholeSystem : IAsyncLifetime
{
    private const string AdminPassword = "Admin-Pass-1";

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:3-management")
        .WithUsername("guest").WithPassword("guest").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();
    private readonly IContainer _elastic = new ContainerBuilder("elasticsearch:8.17.0")
        .WithEnvironment("discovery.type", "single-node")
        .WithEnvironment("xpack.security.enabled", "false")
        .WithEnvironment("ES_JAVA_OPTS", "-Xms512m -Xmx512m")
        .WithPortBinding(9200, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(9200).ForPath("/")))
        .Build();

    private Service<UserApi::Program> _users = default!;
    private Service<NotificationApi::Program> _notifications = default!;
    private Service<TaskApi::Program> _tasks = default!;

    public IServiceProvider TaskServices => _tasks.Services;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), _rabbit.StartAsync(), _redis.StartAsync(), _elastic.StartAsync());

        var shared = new Dictionary<string, string>
        {
            ["Jwt:Key"] = "test-only-key-that-is-at-least-32-characters",
            ["SeedAdmin:Password"] = AdminPassword,
            ["RabbitMQ:Host"] = _rabbit.Hostname,
            ["RabbitMQ:Port"] = _rabbit.GetMappedPublicPort(5672).ToString(),
            ["Redis:ConnectionString"] = _redis.GetConnectionString(),
            ["Elasticsearch:Url"] = $"http://{_elastic.Hostname}:{_elastic.GetMappedPublicPort(9200)}",
            ["Services:UserService"] = "http://users",
            ["Services:NotificationService"] = "http://notifications",
            ["SendGrid:ApiKey"] = "" // Never send real emails
        };
        // The services run inside this process, so their calls to each other go through this
        var network = new Network(host => host == "users" ? _users.Server.CreateHandler() : _notifications.Server.CreateHandler());

        _users = new(shared, Database("UserDb"), network);
        _notifications = new(shared, Database("NotificationDb"), network);
        _tasks = new(shared, Database("TaskDb"), network);

        // Before the services start, because their background work reads the databases at once
        await Migrate<UserDbContext>(Database("UserDb"), o => new UserDbContext(o));
        await Migrate<NotificationDbContext>(Database("NotificationDb"), o => new NotificationDbContext(o));
        await Migrate<TaskDbContext>(Database("TaskDb"), o => new TaskDbContext(o));
        using var scope = _users.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync();
        _ = _notifications.Server;
        _ = _tasks.Server;
    }

    private string Database(string name) =>
        new SqlConnectionStringBuilder(_sql.GetConnectionString()) { InitialCatalog = name }.ConnectionString;

    private static async Task Migrate<T>(string database, Func<DbContextOptions<T>, T> create) where T : DbContext
    {
        await using var db = create(new DbContextOptionsBuilder<T>().UseSqlServer(database).Options);
        await db.Database.MigrateAsync();
    }

    public HttpClient Anonymous => _users.CreateClient();

    public Task<Person> SignInAsAdmin() => SignIn("login", new { username = "admin", password = AdminPassword });

    public Task<Person> Register(string username) => SignIn("register",
        new { username, email = $"{username}@example.com", displayName = username, password = "Passw0rd-1" });

    private async Task<Person> SignIn(string action, object body)
    {
        var response = await Anonymous.PostAsJsonAsync($"/api/auth/{action}", body);
        response.EnsureSuccessStatusCode();
        var session = (await response.Content.ReadFromJsonAsync<JsonNode>())!;
        var token = new AuthenticationHeaderValue("Bearer", (string)session["accessToken"]!);

        var (tasks, notifications) = (_tasks.CreateClient(), _notifications.CreateClient());
        tasks.DefaultRequestHeaders.Authorization = notifications.DefaultRequestHeaders.Authorization = token;
        return new Person((int)session["userId"]!, tasks, notifications);
    }

    public async Task DisposeAsync()
    {
        foreach (var service in new IAsyncDisposable?[] { _tasks, _notifications, _users })
            if (service is not null) await service.DisposeAsync();
        await Task.WhenAll(new IAsyncDisposable[] { _sql, _rabbit, _redis, _elastic }.Select(c => c.DisposeAsync().AsTask()));
    }

    private class Service<TProgram>(Dictionary<string, string> settings, string database, Network network)
        : WebApplicationFactory<TProgram> where TProgram : class
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            foreach (var (name, value) in settings) builder.UseSetting(name, value);
            builder.UseSetting("ConnectionStrings:Database", database);
            builder.ConfigureServices(services =>
                services.ConfigureHttpClientDefaults(c => c.ConfigurePrimaryHttpMessageHandler(() => network)));
        }
    }

    private class Network(Func<string, HttpMessageHandler> serviceAt) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            await new HttpMessageInvoker(serviceAt(request.RequestUri!.Host)).SendAsync(request, ct);

        // The client factories would otherwise dispose what all services share
        protected override void Dispose(bool disposing) { }
    }
}

public record Person(int Id, HttpClient Tasks, HttpClient Notifications)
{
    public async Task<JsonNode> Get(string url) => (await Tasks.GetFromJsonAsync<JsonNode>(url))!;

    public async Task<int> CreateTask(string title, string description = "", string priority = "Medium", string dueDate = "2099-01-31")
    {
        var response = await Tasks.PostAsJsonAsync("/api/tasks",
            new { title, description, dueDate, priority, tags = new[] { "test" } });
        response.EnsureSuccessStatusCode();
        return (int)(await response.Content.ReadFromJsonAsync<JsonNode>())!["id"]!;
    }

    public async Task<string[]> Titles(string query) =>
        (await Get($"/api/tasks/search?{query}"))["items"]!.AsArray().Select(t => (string)t!["title"]!).ToArray();

    public async Task<string[]> Bell() =>
        (await Notifications.GetFromJsonAsync<JsonNode>("/api/notifications"))!.AsArray()
            .Select(n => (string)n!["message"]!).ToArray();
}
