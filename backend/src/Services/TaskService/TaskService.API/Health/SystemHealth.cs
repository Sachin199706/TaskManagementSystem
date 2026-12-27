using Microsoft.Extensions.Diagnostics.HealthChecks;
using Elastic.Clients.Elasticsearch;
using RabbitMQ.Client;
using StackExchange.Redis;
using TaskService.Infrastructure.Data;

namespace TaskService.API.Health;

public record HealthItemDto(string Name, bool Healthy);

/// <summary>The checks behind "System Health" on the admin dashboard.</summary>
public static class SystemHealth
{
    /// <summary>Marks the checks to show, which leaves out the one that MassTransit adds by itself.</summary>
    public const string Tag = "system";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static void AddSystemHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient<ServiceHealthClient>();
        var checks = services.AddHealthChecks().AddDbContextCheck<TaskDbContext>("SQL Server", tags: [Tag])
            .AddCheck<RabbitMqHealthCheck>("RabbitMQ", tags: [Tag])
            .AddCheck<RedisHealthCheck>("Redis", tags: [Tag])
            .AddCheck<ElasticsearchHealthCheck>("Elasticsearch", tags: [Tag]);
        AddService("User service", "Services:UserService");
        AddService("Notification service", "Services:NotificationService");

        // One stopped part must not keep the whole page waiting
        services.PostConfigure<HealthCheckServiceOptions>(options =>
        {
            foreach (var registration in options.Registrations) registration.Timeout = Timeout;
        });

        void AddService(string name, string setting)
        {
            var url = new Uri(new Uri(configuration[setting]
                ?? throw new InvalidOperationException($"{setting} is not set.")), "health");
            checks.AddTypeActivatedCheck<ServiceHealthCheck>(name, failureStatus: null, tags: [Tag], url);
        }
    }
}

/// <summary>
/// Connects to RabbitMQ. This service only sends messages, and for such a service MassTransit's own check
/// stays healthy while RabbitMQ is down.
/// </summary>
public class RabbitMqHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMQ:Host"] ?? "localhost",
            Port = configuration.GetValue("RabbitMQ:Port", 5672),
            UserName = configuration["RabbitMQ:Username"] ?? "guest",
            Password = configuration["RabbitMQ:Password"] ?? "guest",
            AutomaticRecoveryEnabled = false
        };
        try
        {
            await using var connection = await factory.CreateConnectionAsync(ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy(e.Message);
        }
    }
}

public class RedisHealthCheck(IConnectionMultiplexer redis) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        Task.FromResult(redis.IsConnected ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy());
}

public class ElasticsearchHealthCheck(ElasticsearchClient elastic) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        (await elastic.PingAsync(ct)).IsValidResponse ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
}

public class ServiceHealthClient(HttpClient http)
{
    public async Task<bool> IsHealthyAsync(Uri url, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, ct);
        return response.IsSuccessStatusCode;
    }
}

public class ServiceHealthCheck(ServiceHealthClient client, Uri url) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            return await client.IsHealthyAsync(url, ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
        }
        catch (HttpRequestException e)
        {
            return HealthCheckResult.Unhealthy(e.Message);
        }
    }
}
