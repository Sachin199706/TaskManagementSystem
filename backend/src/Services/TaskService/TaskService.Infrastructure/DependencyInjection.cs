using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskService.Application.Common.Interfaces;
using TaskService.Infrastructure.Data;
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

        return services.AddHttpClient<IUserDirectory, UserDirectory>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:UserService"]
                ?? throw new InvalidOperationException("Services:UserService is not set."));
            client.Timeout = TimeSpan.FromSeconds(5);
        });
    }
}
