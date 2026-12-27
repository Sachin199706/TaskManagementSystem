using MassTransit;
using Microsoft.Extensions.Configuration;

namespace BuildingBlocks.Messaging;

public static class RabbitMqExtensions
{
    public static void UsingConfiguredRabbitMq(this IBusRegistrationConfigurator bus, IConfiguration configuration)
    {
        bus.SetKebabCaseEndpointNameFormatter();
        bus.UsingRabbitMq((context, rabbit) =>
        {
            var port = ushort.Parse(configuration["RabbitMQ:Port"] ?? "5672");
            rabbit.Host(configuration["RabbitMQ:Host"] ?? "localhost", port, "/", host =>
            {
                host.Username(configuration["RabbitMQ:Username"] ?? "guest");
                host.Password(configuration["RabbitMQ:Password"] ?? "guest");
            });
            rabbit.UseMessageRetry(r => r.Exponential(
                3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5)));
            rabbit.ConfigureEndpoints(context);
        });
    }
}
