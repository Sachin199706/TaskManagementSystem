using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BuildingBlocks.Messaging;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskService.Infrastructure.Data;

namespace TaskService.IntegrationTests;

public class TaskServiceTests : IAsyncLifetime
{
    private readonly TaskServiceFactory _factory = new();
    private HttpClient _owner = default!;
    private HttpClient _other = default!;
    private HttpClient _admin = default!;

    public async Task InitializeAsync()
    {
        await _factory.InitialiseAsync();
        _owner = _factory.ClientFor(1);
        _other = _factory.ClientFor(2);
        _admin = _factory.ClientFor(9, "Admin");
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static object Form(string title, string priority = "Medium", string dueDate = "2099-01-31", string[]? tags = null) =>
        new { title, description = "", dueDate, priority, tags = tags ?? [] };

    private static async Task<int> Create(HttpClient client, object form, string url = "/api/tasks")
    {
        var response = await client.PostAsJsonAsync(url, form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (int)(await response.Content.ReadFromJsonAsync<JsonNode>())!["id"]!;
    }

    private static async Task<JsonNode> Get(HttpClient client, string url) =>
        (await client.GetFromJsonAsync<JsonNode>(url))!;

    private static Task<HttpResponseMessage> SetStatus(HttpClient client, int id, string newStatus) =>
        client.PatchAsJsonAsync($"/api/tasks/{id}/status", new { newStatus });

    private static async Task<string[]> Titles(HttpClient client, string query) =>
        (await Get(client, $"/api/tasks/search?{query}"))["items"]!.AsArray().Select(t => (string)t!["title"]!).ToArray();

    [Fact]
    public async Task Create_and_read_use_the_values_the_app_expects()
    {
        var id = await Create(_owner, Form("Fix login", "High", tags: ["bug"]));
        var task = await Get(_owner, $"/api/tasks/{id}");

        Assert.Equal("2099-01-31", (string)task["dueDate"]!);
        Assert.Equal("High", (string)task["priority"]!);
        Assert.Equal("Todo", (string)task["status"]!);
        Assert.Equal("bug", (string)task["tags"]![0]!);
        Assert.Equal(1, (int)task["creatorId"]!);
    }

    [Theory]
    [InlineData("", "Low", "2099-01-31")]
    [InlineData("Title", "Highest", "2099-01-31")]
    [InlineData("Title", "Low", "soon")]
    public async Task Bad_input_is_rejected(string title, string priority, string dueDate)
    {
        var response = await _owner.PostAsJsonAsync("/api/tasks", Form(title, priority, dueDate));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Other_users_cannot_see_or_change_a_task_until_it_is_assigned_to_them()
    {
        var id = await Create(_owner, Form("Private"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync($"/api/tasks/{id}")).StatusCode);
        foreach (var path in new[] { "", "/comments", "/history", "/subtasks" })
            Assert.Equal(HttpStatusCode.NotFound, (await _other.GetAsync($"/api/tasks/{id}{path}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.PutAsJsonAsync($"/api/tasks/{id}", Form("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetStatus(_other, id, "InProgress")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _other.PostAsJsonAsync($"/api/tasks/{id}/subtasks", Form("x"))).StatusCode);
        Assert.Empty(await Titles(_other, ""));
        Assert.Single(await Titles(_admin, ""));

        (await _owner.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 2 })).EnsureSuccessStatusCode();
        Assert.Equal(["Private"], await Titles(_other, "assigneeId=2"));

        // Handing it on works, even though user 2 can no longer see it afterwards
        (await _other.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 3 })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await _other.GetAsync($"/api/tasks/{id}")).StatusCode);
    }

    [Fact]
    public async Task Assigning_to_an_unknown_user_is_rejected()
    {
        var id = await Create(_owner, Form("Task"));
        var response = await _owner.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 50 });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Status_follows_the_allowed_steps()
    {
        var id = await Create(_owner, Form("Task"));
        var skipped = await SetStatus(_owner, id, "Completed");
        Assert.Equal(HttpStatusCode.Conflict, skipped.StatusCode);
        Assert.Contains("cannot move from Todo to Completed", await skipped.Content.ReadAsStringAsync());

        foreach (var status in new[] { "InProgress", "Review", "Completed", "InProgress", "Cancelled", "Todo" })
            Assert.Equal(HttpStatusCode.OK, (await SetStatus(_owner, id, status)).StatusCode);
    }

    [Fact]
    public async Task Search_filters_sorts_and_pages()
    {
        await Create(_owner, Form("Beta 50%", "Low", "2099-01-01"));
        await Create(_owner, Form("Alpha", "Urgent", "2099-03-01"));
        await Create(_owner, Form("Gamma", "High", "2099-02-01"));

        Assert.Equal(["Alpha", "Gamma", "Beta 50%"], await Titles(_owner, "sortBy=priority&sortDirection=desc"));
        Assert.Equal(["Beta 50%", "Gamma", "Alpha"], await Titles(_owner, "sortBy=dueDate&sortDirection=asc"));
        Assert.Equal(["Alpha", "Beta 50%", "Gamma"], await Titles(_owner, "sortBy=title&sortDirection=asc"));
        Assert.Equal(["Beta 50%"], await Titles(_owner, "titleContains=0%25"));
        Assert.Equal(["Gamma"], await Titles(_owner, "priority=High&status=Todo&dueDateFrom=2099-01-15"));
        Assert.Equal(["Gamma"], await Titles(_owner, "sortBy=title&sortDirection=asc&page=2&pageSize=2"));
        Assert.Equal(HttpStatusCode.BadRequest, (await _owner.GetAsync("/api/tasks/search?sortBy=password")).StatusCode);
    }

    [Fact]
    public async Task Edit_and_status_changes_are_written_to_the_history()
    {
        var id = await Create(_owner, Form("Old"));
        (await _owner.PutAsJsonAsync($"/api/tasks/{id}", Form("New", "Urgent"))).EnsureSuccessStatusCode();
        (await SetStatus(_owner, id, "InProgress")).EnsureSuccessStatusCode();
        // Saving without a change adds nothing
        (await _owner.PutAsJsonAsync($"/api/tasks/{id}", Form("New", "Urgent"))).EnsureSuccessStatusCode();

        var history = (await Get(_owner, $"/api/tasks/{id}/history")).AsArray();
        Assert.Equal(["STATUS_CHANGED", "PRIORITY_CHANGED", "UPDATED", "CREATED"],
            history.Select(l => (string)l!["changeType"]!));
        Assert.Equal("Title: Old", (string)history[2]!["oldValue"]!);
        Assert.Equal("Title: New", (string)history[2]!["newValue"]!);
    }

    [Fact]
    public async Task Comments_and_subscriptions_work()
    {
        var id = await Create(_owner, Form("Task"));
        foreach (var content in new[] { "First", "Second" })
            (await _owner.PostAsJsonAsync($"/api/tasks/{id}/comments", new { content })).EnsureSuccessStatusCode();
        Assert.Equal("Second", (string)(await Get(_owner, $"/api/tasks/{id}/comments"))[0]!["content"]!);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _owner.PostAsJsonAsync($"/api/tasks/{id}/comments", new { content = " " })).StatusCode);

        for (var i = 0; i < 2; i++)
            (await _owner.PostAsJsonAsync($"/api/tasks/{id}/subscribe", new { })).EnsureSuccessStatusCode();
        Assert.True((bool)(await Get(_owner, $"/api/tasks/{id}"))["isSubscribed"]!);
        (await _owner.DeleteAsync($"/api/tasks/{id}/subscribe")).EnsureSuccessStatusCode();
        Assert.False((bool)(await Get(_owner, $"/api/tasks/{id}"))["isSubscribed"]!);
    }

    [Fact]
    public async Task Only_an_admin_can_delete_and_the_whole_tree_goes_but_the_log_stays()
    {
        var id = await Create(_owner, Form("Parent"));
        var child = await Create(_owner, Form("Child"), $"/api/tasks/{id}/subtasks");
        var grandchild = await Create(_owner, Form("Grandchild"), $"/api/tasks/{child}/subtasks");
        (await _owner.PostAsJsonAsync($"/api/tasks/{child}/comments", new { content = "Hi" })).EnsureSuccessStatusCode();
        Assert.Equal(1, (int)(await Get(_owner, $"/api/tasks/{id}"))["subtasks"]![0]!["subtaskCount"]!);
        Assert.Equal("Child", (string)Assert.Single((await Get(_owner, $"/api/tasks/{id}/subtasks")).AsArray())!["title"]!);

        Assert.Equal(HttpStatusCode.Forbidden, (await _owner.DeleteAsync($"/api/tasks/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"/api/tasks/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync($"/api/tasks/{grandchild}")).StatusCode);

        var logs = await Get(_admin, "/api/admin/audit-logs?changeType=DELETED");
        Assert.Equal(3, (int)logs["total"]!);
    }

    [Fact]
    public async Task Metrics_count_open_overdue_tasks_and_are_for_admins_only()
    {
        await Create(_owner, Form("Late", "Urgent", "2020-01-01"));
        var cancelled = await Create(_owner, Form("Late but cancelled", "Urgent", "2020-01-01"));
        (await SetStatus(_owner, cancelled, "Cancelled")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await _owner.GetAsync("/api/admin/metrics")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _owner.GetAsync("/api/admin/audit-logs")).StatusCode);
        var metrics = await Get(_admin, "/api/admin/metrics");
        Assert.Equal(2, (int)metrics["totalTasks"]!);
        Assert.Equal(1, (int)metrics["cancelledCount"]!);
        Assert.Equal(1, (int)metrics["overdueCount"]!);
        Assert.Equal(1, (int)metrics["urgentCount"]!);
    }

    [Fact]
    public async Task Second_of_two_simultaneous_edits_is_refused()
    {
        var id = await Create(_owner, Form("Task"));
        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();
        var a = first.ServiceProvider.GetRequiredService<TaskDbContext>();
        var b = second.ServiceProvider.GetRequiredService<TaskDbContext>();
        var taskA = await a.Tasks.SingleAsync(t => t.Id == id);
        var taskB = await b.Tasks.SingleAsync(t => t.Id == id);

        taskA.Assign(2, 1);
        await a.SaveChangesAsync();
        taskB.Assign(3, 1);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    private TaskActivity[] Announced() => _factory.Services.GetRequiredService<ITestHarness>()
        .Published.Select<TaskActivity>().Select(p => p.Context.Message).ToArray();

    [Fact]
    public async Task Activity_is_announced_to_followers_but_not_to_the_person_who_did_it()
    {
        var id = await Create(_owner, Form("Task"));
        (await _owner.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 2 })).EnsureSuccessStatusCode();
        (await _admin.PostAsJsonAsync($"/api/tasks/{id}/subscribe", new { })).EnsureSuccessStatusCode();
        (await _other.PostAsJsonAsync($"/api/tasks/{id}/comments", new { content = "Hi" })).EnsureSuccessStatusCode();
        (await SetStatus(_other, id, "InProgress")).EnsureSuccessStatusCode();
        await Create(_other, Form("Child"), $"/api/tasks/{id}/subtasks");
        (await _owner.PutAsJsonAsync($"/api/tasks/{id}", Form("Renamed", "Urgent"))).EnsureSuccessStatusCode();
        (await _admin.DeleteAsync($"/api/tasks/{id}")).EnsureSuccessStatusCode();

        Assert.Equal(
            ["TaskCreated ", "Assigned 2", "Comment 1,9", "StatusChanged 1,9", "TaskCreated 1,9", "Updated 2,9", "Deleted 1,2"],
            Announced().Select(a => $"{a.Type} {string.Join(",", a.RecipientIds.Order())}"));
    }

    [Fact]
    public async Task Nothing_is_announced_when_nothing_changed()
    {
        var id = await Create(_owner, Form("Task"));
        (await _owner.PutAsJsonAsync($"/api/tasks/{id}", Form("Task"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await SetStatus(_owner, id, "Completed")).StatusCode);
        Assert.Single(Announced());
    }

    [Fact]
    public async Task My_tasks_are_the_ones_I_created_or_am_assigned_to()
    {
        var assigned = await Create(_owner, Form("Assigned to admin", dueDate: "2027-02-01"));
        (await _owner.PostAsJsonAsync($"/api/tasks/{assigned}/assign", new { assigneeId = 9 })).EnsureSuccessStatusCode();
        (await SetStatus(_owner, assigned, "InProgress")).EnsureSuccessStatusCode();
        await Create(_admin, Form("Created by admin"));
        await Create(_owner, Form("Not the admin's"));

        Assert.Equal(["Assigned to admin", "Created by admin"], await Titles(_admin, "mine=true&sortBy=title&sortDirection=asc"));
        Assert.Equal("{\"total\":2,\"inProgress\":1,\"inReview\":0,\"overdue\":1}",
            await _admin.GetStringAsync("/api/tasks/my-summary?today=2027-02-02"));
        Assert.Equal(0, (int)(await Get(_admin, "/api/tasks/my-summary?today=2027-02-01"))["overdue"]!);
    }

    [Fact]
    public async Task Health_reports_each_part_and_is_for_admins_only()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _owner.GetAsync("/api/admin/health")).StatusCode);
        var health = (await Get(_admin, "/api/admin/health")).AsArray()
            .ToDictionary(i => (string)i!["name"]!, i => (bool)i!["healthy"]!);

        Assert.True(health["SQL Server"]);
        Assert.Equal(6, health.Count);
        Assert.False(health["RabbitMQ"]);
        Assert.False(health["Redis"]);
        Assert.False(health["Elasticsearch"]);
        Assert.False(health["User service"]);
        Assert.False(health["Notification service"]);
    }

    [Fact]
    public async Task Results_come_from_the_cache_until_something_changes()
    {
        var id = await Create(_owner, Form("Before"));
        await Get(_owner, $"/api/tasks/{id}");
        await Titles(_owner, "");

        // A change behind the application's back shows that the answer really comes from the cache
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<TaskDbContext>().Tasks
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Title, "Hidden"));
        Assert.Equal("Before", (string)(await Get(_owner, $"/api/tasks/{id}"))["title"]!);
        Assert.Equal(["Before"], await Titles(_owner, ""));
        Assert.Equal(HttpStatusCode.NotFound, (await _other.GetAsync($"/api/tasks/{id}")).StatusCode);
        Assert.Empty(await Titles(_other, ""));

        (await _owner.PutAsJsonAsync($"/api/tasks/{id}", Form("After"))).EnsureSuccessStatusCode();
        Assert.Equal("After", (string)(await Get(_owner, $"/api/tasks/{id}"))["title"]!);
        Assert.Equal(["After"], await Titles(_owner, ""));
    }

    [Fact]
    public async Task Text_search_adds_matches_but_never_shows_a_task_of_somebody_else()
    {
        var mine = await Create(_owner, Form("Mine"));
        var notMine = await Create(_other, Form("Not mine"));
        await Create(_owner, Form("Invoice"));
        _factory.TextSearch.Results["Invoice"] = [mine, notMine];

        Assert.Equal(["Invoice", "Mine"], await Titles(_owner, "titleContains=Invoice&sortBy=title&sortDirection=asc"));
    }
}
