using System.Net;

namespace APIGateway.IntegrationTests;

public class GatewayTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private static Task<HttpResponseMessage> Send(HttpClient client, string method, string url) =>
        client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

    [Theory]
    [InlineData("GET", "/api/tasks/search?status=Todo&page=2", "tasks")]
    [InlineData("POST", "/api/tasks", "tasks")]
    [InlineData("PUT", "/api/tasks/5", "tasks")]
    [InlineData("PATCH", "/api/tasks/5/status", "tasks")]
    [InlineData("DELETE", "/api/tasks/5", "tasks")]
    [InlineData("GET", "/api/users?page=1&pageSize=100", "users")]
    [InlineData("PUT", "/api/users/2/role", "users")]
    [InlineData("DELETE", "/api/users/2", "users")]
    [InlineData("GET", "/api/admin/audit-logs?page=1", "tasks")]
    [InlineData("GET", "/api/notifications", "notifications")]
    [InlineData("PUT", "/api/notifications/3/read", "notifications")]
    [InlineData("DELETE", "/api/notifications", "notifications")]
    public async Task Request_reaches_its_service_unchanged_and_with_the_token(string method, string url, string service)
    {
        var response = await Send(factory.ClientFor(1, "Admin"), method, url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // The gateway adds a slash when nothing follows the route's name, and the services accept both
        Assert.Equal($"{service}: {method} {url} with token",
            (await response.Content.ReadAsStringAsync()).Replace("/?", "?").Replace("/ with", " with"));
    }

    [Theory]
    [InlineData("login")]
    [InlineData("register")]
    [InlineData("refresh")]
    [InlineData("logout")]
    public async Task Signing_in_needs_no_token(string action)
    {
        var response = await Send(factory.CreateClient(), "POST", $"/api/auth/{action}");
        Assert.Equal($"users: POST /api/auth/{action}", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/tasks/5")]
    [InlineData("/api/users")]
    [InlineData("/api/admin/metrics")]
    [InlineData("/api/notifications")]
    public async Task Everything_else_needs_a_valid_token(string url)
    {
        var clients = new[]
        {
            factory.CreateClient(),
            factory.ClientFor(1, "Admin", key: "another-key-that-is-at-least-32-characters"),
            factory.ClientFor(1, "Admin", minutesValid: -10)
        };
        foreach (var client in clients)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Admin_addresses_are_for_admins_only() =>
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(1).GetAsync("/api/admin/metrics")).StatusCode);

    [Fact]
    public async Task Unknown_address_is_not_passed_on() =>
        Assert.Equal(HttpStatusCode.NotFound, (await factory.ClientFor(1).GetAsync("/api/secrets")).StatusCode);

    [Fact]
    public async Task One_person_gets_100_task_requests_a_minute_without_slowing_down_others()
    {
        var busy = factory.ClientFor(501);
        for (var i = 0; i < 100; i++)
            Assert.Equal(HttpStatusCode.OK, (await busy.GetAsync("/api/tasks/5")).StatusCode);

        var refused = await busy.GetAsync("/api/tasks/5");
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("Too many requests", await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await busy.GetAsync("/api/notifications")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.ClientFor(502).GetAsync("/api/tasks/5")).StatusCode);
    }

    [Fact]
    public async Task Only_the_Angular_app_may_call_from_a_browser()
    {
        async Task<bool> Allowed(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/tasks/5");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "PUT");
            return (await factory.CreateClient().SendAsync(request)).Headers.Contains("Access-Control-Allow-Origin");
        }
        Assert.True(await Allowed("http://localhost:4200"));
        Assert.False(await Allowed("http://example.com"));
    }
}
