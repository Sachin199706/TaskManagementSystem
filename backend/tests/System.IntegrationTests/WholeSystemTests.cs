using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskService.Application.Common.Interfaces;
using TaskService.Infrastructure.Data;

namespace WholeSystem.IntegrationTests;

public class WholeSystemTests(WholeSystem system) : IClassFixture<WholeSystem>
{
    // Everybody in these tests shares one database, so each test uses people and words of its own
    private static string NewName() => $"u{Guid.NewGuid():N}"[..16];

    private static async Task Eventually<T>(T expected, Func<Task<T>> read)
    {
        var giveUp = DateTime.UtcNow.AddSeconds(30);
        var actual = await read();
        while (!Equals(expected, actual) && DateTime.UtcNow < giveUp)
        {
            await Task.Delay(250);
            actual = await read();
        }
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Assignment_travels_through_RabbitMQ_to_the_other_persons_bell()
    {
        var (owner, colleague) = (await system.Register(NewName()), await system.Register(NewName()));
        var id = await owner.CreateTask("Fix login");

        // The Task service asks the real User service if this person exists
        var unknown = await owner.Tasks.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = 999_999 });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        (await owner.Tasks.PostAsJsonAsync($"/api/tasks/{id}/assign", new { assigneeId = colleague.Id })).EnsureSuccessStatusCode();
        (await colleague.Tasks.PatchAsJsonAsync($"/api/tasks/{id}/status", new { newStatus = "InProgress" })).EnsureSuccessStatusCode();

        await Eventually("You were assigned \"Fix login\"", async () => string.Join("|", await colleague.Bell()));
        await Eventually("\"Fix login\" moved to In Progress", async () => string.Join("|", await owner.Bell()));
    }

    [Fact]
    public async Task Elasticsearch_finds_descriptions_with_typos_until_the_task_is_deleted()
    {
        var owner = await system.Register(NewName());
        var id = await owner.CreateTask("Paperwork", "Send the quarterly invoice to accounting");
        var search = system.TaskServices.GetRequiredService<ITaskTextSearch>();
        async Task<bool> Finds(string text) => (await search.FindTaskIdsAsync(text, default)).Contains(id);

        await Eventually(true, () => Finds("invoice"));
        Assert.True(await Finds("invioce"));
        Assert.True(await Finds("quarterly inv"));
        Assert.False(await Finds("holiday"));
        Assert.Equal(["Paperwork"], await owner.Titles("titleContains=acounting"));
        Assert.Empty(await (await system.Register(NewName())).Titles("titleContains=accounting"));

        (await (await system.SignInAsAdmin()).Tasks.DeleteAsync($"/api/tasks/{id}")).EnsureSuccessStatusCode();
        await Eventually(false, () => Finds("invoice"));
    }

    [Fact]
    public async Task Redis_answers_until_something_changes()
    {
        var owner = await system.Register(NewName());
        var id = await owner.CreateTask("Before");
        async Task<string> Title() => (string)(await owner.Get($"/api/tasks/{id}"))["title"]!;
        Assert.Equal("Before", await Title());

        // A change behind the application's back shows that the answer really comes from Redis
        using (var scope = system.TaskServices.CreateScope())
            await scope.ServiceProvider.GetRequiredService<TaskDbContext>().Tasks.Where(t => t.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Title, "Hidden"));
        Assert.Equal("Before", await Title());

        await owner.CreateTask("Any other change");
        Assert.Equal("Hidden", await Title());
    }

    [Fact]
    public async Task SQL_Server_filters_sorts_pages_and_counts()
    {
        var owner = await system.Register(NewName());
        await owner.CreateTask("Beta 50%", priority: "Low", dueDate: "2020-01-01");
        await owner.CreateTask("Alpha", priority: "Urgent", dueDate: "2099-03-01");
        await owner.CreateTask("Gamma", priority: "High", dueDate: "2099-02-01");

        Assert.Equal(["Alpha", "Gamma", "Beta 50%"], await owner.Titles("sortBy=priority&sortDirection=desc"));
        Assert.Equal(["Beta 50%", "Gamma", "Alpha"], await owner.Titles("sortBy=dueDate&sortDirection=asc"));
        Assert.Equal(["Gamma"], await owner.Titles("sortBy=title&sortDirection=asc&page=2&pageSize=2"));
        Assert.Equal(["Gamma"], await owner.Titles("priority=High&status=Todo&dueDateFrom=2099-01-15&hasSubtasks=false"));
        Assert.Equal(["Beta 50%"], await owner.Titles("titleContains=0%25"));
        Assert.Equal(1, (int)(await owner.Get("/api/tasks/my-summary?today=2027-01-01"))["overdue"]!);
    }

    [Fact]
    public async Task SQL_Server_refuses_the_second_of_two_simultaneous_edits()
    {
        var id = await (await system.Register(NewName())).CreateTask("Task");
        using var first = system.TaskServices.CreateScope();
        using var second = system.TaskServices.CreateScope();
        var a = first.ServiceProvider.GetRequiredService<TaskDbContext>();
        var b = second.ServiceProvider.GetRequiredService<TaskDbContext>();
        var taskA = await a.Tasks.SingleAsync(t => t.Id == id);
        var taskB = await b.Tasks.SingleAsync(t => t.Id == id);

        taskA.Assign(2, 1);
        await a.SaveChangesAsync();
        taskB.Assign(3, 1);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    [Fact]
    public async Task Same_name_registered_many_times_at_once_gives_one_account()
    {
        var username = NewName();
        var client = system.Anonymous;
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.PostAsJsonAsync("/api/auth/register",
            new { username, email = $"{username}@example.com", displayName = "Test", password = "Passw0rd-1" })));

        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, answers.Count(a => a.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Deleting_a_task_takes_its_subtasks_and_comments_along()
    {
        var owner = await system.Register(NewName());
        var admin = await system.SignInAsAdmin();
        var id = await owner.CreateTask("Parent");
        var form = new { title = "Child", description = "", dueDate = "2099-01-31", priority = "Low", tags = Array.Empty<string>() };
        (await owner.Tasks.PostAsJsonAsync($"/api/tasks/{id}/subtasks", form)).EnsureSuccessStatusCode();
        (await owner.Tasks.PostAsJsonAsync($"/api/tasks/{id}/comments", new { content = "Hi" })).EnsureSuccessStatusCode();
        (await owner.Tasks.PostAsJsonAsync($"/api/tasks/{id}/subscribe", new { })).EnsureSuccessStatusCode();

        (await admin.Tasks.DeleteAsync($"/api/tasks/{id}")).EnsureSuccessStatusCode();
        Assert.Empty(await owner.Titles(""));
    }

    [Fact]
    public async Task Health_page_shows_every_part_working()
    {
        var admin = await system.SignInAsAdmin();
        await Eventually("", async () => string.Join(", ", (await admin.Get("/api/admin/health")).AsArray()
            .Where(i => !(bool)i!["healthy"]!).Select(i => (string)i!["name"]!)));
        Assert.Equal(6, (await admin.Get("/api/admin/health")).AsArray().Count);
    }
}
