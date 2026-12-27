using BuildingBlocks.Messaging;
using Elastic.Clients.Elasticsearch;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using TaskService.Application.Common.Interfaces;
using TaskService.Infrastructure.Caching;
using TaskService.Infrastructure.Data;
using TaskService.Infrastructure.Search;
using TaskService.Infrastructure.Users;

namespace TaskService.Infrastructure;

public static class DependencyInjection
{
    /// <returns>The User service client, so that the API can add the caller's token to it.</returns>
    public static IHttpClientBuilder AddInfrastructureServices(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<TaskDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("Database")));
        services.AddScoped<ITaskRepository, TaskRepository>();

        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var redis = ConfigurationOptions.Parse(configuration["Redis:ConnectionString"] ?? "localhost:6379");
            // Without Redis, start anyway and go to the database at once instead of waiting
            redis.AbortOnConnectFail = false;
            redis.BacklogPolicy = BacklogPolicy.FailFast;
            redis.ConnectTimeout = redis.AsyncTimeout = redis.SyncTimeout = 1000;
            return ConnectionMultiplexer.Connect(redis);
        });
        services.AddStackExchangeRedisCache(_ => { });
        services.AddOptions<RedisCacheOptions>().Configure<IConnectionMultiplexer>((options, redis) =>
        {
            options.InstanceName = "tasks:";
            options.ConnectionMultiplexerFactory = () => Task.FromResult(redis);
        });
        services.AddSingleton<IQueryCache, RedisQueryCache>();

        services.AddSingleton(new ElasticsearchClient(
            new ElasticsearchClientSettings(new Uri(configuration["Elasticsearch:Url"] ?? "http://localhost:9200"))
                .DefaultIndex(TaskDocument.Index).RequestTimeout(TimeSpan.FromSeconds(3))));
        services.AddSingleton<ITaskTextSearch, TaskTextSearch>();
        services.AddHostedService<TaskIndexer>();

        services.AddMassTransit(bus =>
        {
            bus.AddEntityFrameworkOutbox<TaskDbContext>(outbox =>
            {
                outbox.QueryDelay = TimeSpan.FromSeconds(1);
                outbox.UseSqlServer();
                outbox.UseBusOutbox();
                outbox.DisableInboxCleanupService(); // This service only sends
            });
            bus.UsingConfiguredRabbitMq(configuration);
        });

        return services.AddHttpClient<IUserDirectory, UserDirectory>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:UserService"]
                ?? throw new InvalidOperationException("Services:UserService is not set."));
            client.Timeout = TimeSpan.FromSeconds(5);
        });
    }
}
