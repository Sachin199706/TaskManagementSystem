using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using BuildingBlocks.Messaging;
using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using NotificationService.API.Data;

namespace NotificationService.IntegrationTests;

public class NotificationServiceTests : IAsyncLifetime
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private readonly NotificationServiceFactory _factory = new();
    private ITestHarness Bus => _factory.Services.GetRequiredService<ITestHarness>();

    public Task InitializeAsync() => _factory.InitialiseAsync();
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task Publish(string type, string? detail, int[] recipients, Guid? messageId = null)
    {
        var id = messageId ?? NewId.NextGuid();
        await Bus.Bus.Publish(new TaskActivity(7, "Fix login", 1, type, detail, recipients), c => c.MessageId = id);
        Assert.True(await Bus.Consumed.Any<TaskActivity>(m => m.Context.MessageId == id));
    }

    private static async Task<NotificationDto[]> Bell(HttpClient client) =>
        (await client.GetFromJsonAsync<NotificationDto[]>("/api/notifications"))!;

    private async Task<Channel<T>> Listen<T>(HubConnection hub, string method)
    {
        var received = Channel.CreateUnbounded<T>();
        hub.On<T>(method, m => received.Writer.TryWrite(m));
        await hub.StartAsync();
        return received;
    }

    [Fact]
    public async Task Each_person_gets_their_own_text_and_sees_only_their_own_bell()
    {
        await Publish(TaskActivityType.Assigned, "2", [2, 3]);
        await Publish(TaskActivityType.StatusChanged, "InProgress", [2]);

        Assert.Equal(["\"Fix login\" moved to In Progress", "You were assigned \"Fix login\""],
            (await Bell(_factory.ClientFor(2))).Select(n => n.Message));
        Assert.Equal("\"Fix login\" was assigned to user #2", Assert.Single(await Bell(_factory.ClientFor(3))).Message);
        Assert.Empty(await Bell(_factory.ClientFor(4)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/notifications")).StatusCode);
    }

    [Fact]
    public async Task Message_that_arrives_twice_is_stored_once()
    {
        var id = NewId.NextGuid();
        await Publish(TaskActivityType.Comment, null, [2], id);
        await Bus.Bus.Publish(new TaskActivity(7, "Fix login", 1, TaskActivityType.Comment, null, [2]), c => c.MessageId = id);
        await Publish(TaskActivityType.Deleted, null, [2]);
        Assert.Equal(["Deleted", "Comment"], (await Bell(_factory.ClientFor(2))).Select(n => n.Type));
        Assert.Null((await Bell(_factory.ClientFor(2)))[0].TaskId);
    }

    [Fact]
    public async Task Reading_and_clearing_change_only_your_own_notifications()
    {
        await Publish(TaskActivityType.Comment, null, [2, 3]);
        await Publish(TaskActivityType.Updated, null, [2]);
        var (mine, other) = (_factory.ClientFor(2), _factory.ClientFor(3));

        var othersId = (await Bell(other))[0].Id;
        (await mine.PutAsync($"/api/notifications/{othersId}/read", null)).EnsureSuccessStatusCode();
        Assert.False((await Bell(other))[0].Read);

        (await mine.PutAsync($"/api/notifications/{(await Bell(mine))[0].Id}/read", null)).EnsureSuccessStatusCode();
        Assert.Equal([true, false], (await Bell(mine)).Select(n => n.Read));
        (await mine.PutAsync("/api/notifications/read", null)).EnsureSuccessStatusCode();
        Assert.All(await Bell(mine), n => Assert.True(n.Read));

        (await mine.DeleteAsync("/api/notifications")).EnsureSuccessStatusCode();
        Assert.Empty(await Bell(mine));
        Assert.Single(await Bell(other));
    }

    [Fact]
    public async Task Live_push_reaches_the_recipient_the_admins_and_whoever_has_the_task_open()
    {
        await using var user = _factory.HubFor(2);
        await using var admin = _factory.HubFor(9, "Admin");
        await using var viewer = _factory.HubFor(4);
        var toUser = await Listen<NotificationDto>(user, "Notification");
        var toAdmin = await Listen<NotificationDto>(admin, "Notification");
        var toViewer = await Listen<int>(viewer, "TaskChanged");
        await viewer.InvokeAsync("JoinTaskGroup", 7);

        await Publish(TaskActivityType.Created, null, [2]);

        Assert.Equal("New subtask \"Fix login\"", (await toUser.Reader.ReadAsync().AsTask().WaitAsync(Wait)).Message);
        var alert = await toAdmin.Reader.ReadAsync().AsTask().WaitAsync(Wait);
        Assert.Equal("AdminAlert", alert.Type);
        Assert.Null(alert.Id);
        Assert.Equal(7, await toViewer.Reader.ReadAsync().AsTask().WaitAsync(Wait));
        Assert.False(toUser.Reader.TryRead(out _)); // No admin alert for a normal user
    }

    [Fact]
    public async Task Live_connection_needs_a_token()
    {
        var response = await _factory.CreateClient().PostAsync("/hubs/notifications/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
