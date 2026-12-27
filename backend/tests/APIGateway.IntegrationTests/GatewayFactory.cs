using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace APIGateway.IntegrationTests;

/// <summary>
/// Runs the real gateway with its real routes. In place of each service, a small server on a free port answers
/// with the name of the service and the request that reached it.
/// </summary>
public class GatewayFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Key = "test-only-key-that-is-at-least-32-characters";

    // The ports in ocelot.json
    private static readonly Dictionary<int, string> ServiceNames =
        new() { [5001] = "tasks", [5002] = "users", [5003] = "notifications" };

    private readonly Dictionary<int, WebApplication> _services = [];

    public async Task InitializeAsync()
    {
        foreach (var (port, name) in ServiceNames)
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            app.Run(context => context.Response.WriteAsync(
                $"{name}: {context.Request.Method} {context.Request.Path}{context.Request.QueryString}"
                + (context.Request.Headers.Authorization.Count > 0 ? " with token" : "")));
            await app.StartAsync();
            _services[port] = app;
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", Key);
        builder.ConfigureAppConfiguration((context, configuration) =>
        {
            var routes = new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(context.HostingEnvironment.ContentRootPath, "ocelot.json")).Build()
                .GetSection("Routes").GetChildren();
            configuration.AddInMemoryCollection(routes.Select(route =>
            {
                var address = $"{route.Path}:DownstreamHostAndPorts:0";
                var service = _services[route.GetValue<int>("DownstreamHostAndPorts:0:Port")];
                return new[]
                {
                    KeyValuePair.Create<string, string?>($"{address}:Host", "127.0.0.1"),
                    KeyValuePair.Create<string, string?>($"{address}:Port", new Uri(service.Urls.Single()).Port.ToString())
                };
            }).SelectMany(settings => settings));
        });
    }

    public HttpClient ClientFor(int userId, string role = "User", string key = Key, int minutesValid = 5)
    {
        var expires = DateTime.UtcNow.AddMinutes(minutesValid);
        var token = new JwtSecurityToken("TaskManagement", "TaskManagement",
            [new Claim("sub", userId.ToString()), new Claim("Role", role)],
            notBefore: expires.AddHours(-1), expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        foreach (var service in _services.Values) await service.DisposeAsync();
    }
}
