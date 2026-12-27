using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace TaskService.IntegrationTests;

/// <summary>What happens when the parts that this service depends on refuse, fail or are not there.</summary>
public class OtherPartsTests
{
    private class StubUserService(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(answer(request));

        // The client factory would otherwise dispose the shared stub
        protected override void Dispose(bool disposing) { }
    }

    private static async Task<int> CreateTask(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync("/api/tasks",
            new { title, description = "", dueDate = "2099-01-31", priority = "Low", tags = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (int)(await response.Content.ReadFromJsonAsync<JsonNode>())!["id"]!;
    }

    [Fact]
    public async Task Assigning_asks_the_user_service_as_the_person_who_assigns()
    {
        var asked = new List<string>();
        await using var factory = new TaskServiceFactory
        {
            UserService = new StubUserService(request =>
            {
                asked.Add($"{request.RequestUri!.AbsolutePath} {request.Headers.Authorization}");
                return new HttpResponseMessage(
                    request.RequestUri.AbsolutePath.EndsWith("/2") ? HttpStatusCode.OK : HttpStatusCode.NotFound);
            })
        };
        await factory.InitialiseAsync();
        var client = factory.ClientFor(1);
        var id = await CreateTask(client, "Task");

        var known = await client.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 2 });
        var unknown = await client.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 50 });

        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        var token = client.DefaultRequestHeaders.Authorization;
        Assert.Equal([$"/api/users/2 {token}", $"/api/users/50 {token}"], asked);
    }

    [Theory]
    [InlineData("error")]
    [InlineData("no connection")]
    [InlineData("timeout")]
    public async Task Assigning_changes_nothing_when_the_user_service_fails(string failure)
    {
        await using var factory = new TaskServiceFactory
        {
            UserService = new StubUserService(_ => failure switch
            {
                "error" => new HttpResponseMessage(HttpStatusCode.InternalServerError),
                "timeout" => throw new TaskCanceledException(),
                _ => throw new HttpRequestException()
            })
        };
        await factory.InitialiseAsync();
        var client = factory.ClientFor(1);
        var id = await CreateTask(client, "Task");

        var response = await client.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 2 });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("Try again in a moment", await response.Content.ReadAsStringAsync());
        Assert.Null((await client.GetFromJsonAsync<JsonNode>($"/api/tasks/{id}"))!["assigneeId"]);
    }

    [Fact]
    public async Task Tasks_and_title_search_work_without_Redis_and_Elasticsearch()
    {
        await using var factory = new TaskServiceFactory { OptionalPartsAreDown = true };
        await factory.InitialiseAsync();
        var client = factory.ClientFor(1);
        var id = await CreateTask(client, "Invoice");
        await CreateTask(client, "Other");

        Assert.Equal("Invoice", (string)(await client.GetFromJsonAsync<JsonNode>($"/api/tasks/{id}"))!["title"]!);
        var found = await client.GetFromJsonAsync<JsonNode>("/api/tasks/search?titleContains=voice");
        Assert.Equal(1, (int)found!["total"]!);
    }
}
