using BuildingBlocks.Messaging;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NotificationService.API.Consumers;
using NotificationService.API.Data;
using System.Net;
using System.Text.Json.Nodes;

namespace NotificationService.IntegrationTests;

public class EmailTests : IAsyncLifetime
{
    private readonly StubHttp _http = new();
    private readonly NotificationServiceFactory _factory;
    private ITestHarness Bus => _factory.Services.GetRequiredService<ITestHarness>();

    public EmailTests() => _factory = new NotificationServiceFactory { Http = _http };
    public Task InitializeAsync() => _factory.InitialiseAsync();
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task Publish(string type, params int[] recipients)
    {
        var id = NewId.NextGuid();
        await Bus.Bus.Publish(new TaskActivity(7, "Fix <login>", 1, type, "2", recipients), c => c.MessageId = id);
        Assert.True(await Bus.Consumed.Any<TaskActivity>(m => m.Context.MessageId == id));
    }

    private async Task WaitForStatus(int userId, EmailStatus? expected)
    {
        for (var i = 0; i < 100; i++)
        {
            using var scope = _factory.Services.CreateScope();
            var row = await scope.ServiceProvider.GetRequiredService<NotificationDbContext>()
                .Notifications.SingleOrDefaultAsync(n => n.UserId == userId);
            if (row is not null && row.EmailStatus == expected) return;
            await Task.Delay(100);
        }
        Assert.Fail($"User {userId} never got email status {expected?.ToString() ?? "none"}.");
    }

    [Fact]
    public async Task Each_recipient_gets_one_email_with_safe_html_and_a_link()
    {
        await Publish(TaskActivityType.Assigned, 2, 4);
        await WaitForStatus(2, EmailStatus.Sent);
        await WaitForStatus(4, null); // Deactivated

        // The same request again must not send a second email
        using (var scope = _factory.Services.CreateScope())
        {
            var id = await scope.ServiceProvider.GetRequiredService<NotificationDbContext>()
                .Notifications.Where(n => n.UserId == 2).Select(n => n.Id).SingleAsync();
            var again = NewId.NextGuid();
            await Bus.Bus.Publish(new SendEmail(id), c => c.MessageId = again);
            Assert.True(await Bus.Consumed.Any<SendEmail>(m => m.Context.MessageId == again));
        }

        var email = JsonNode.Parse(Assert.Single(_http.Emails))!;
        Assert.Equal("tasks@example.com", (string)email["from"]!["email"]!);
        Assert.Equal("user2@example.com", (string)email["personalizations"]![0]!["to"]![0]!["email"]!);
        Assert.Equal("You were assigned \"Fix <login>\"", (string)email["personalizations"]![0]!["subject"]!);
        var html = (string)email["content"]![1]!["value"]!;
        Assert.Contains("Hi User &lt;2&gt;", html);
        Assert.Contains("Fix &lt;login&gt;", html);
        Assert.Contains("http://localhost:4200/tasks/7", html);
    }

    [Fact]
    public async Task Refused_email_is_marked_failed_and_the_notification_stays()
    {
        _http.SendGridAnswer = HttpStatusCode.Forbidden;
        await Publish(TaskActivityType.Comment, 2);
        await WaitForStatus(2, EmailStatus.Failed);
    }

    [Fact]
    public async Task Edits_and_deletions_are_not_emailed()
    {
        await Publish(TaskActivityType.Updated, 2);
        await Publish(TaskActivityType.Deleted, 3);
        await WaitForStatus(2, null);
        await WaitForStatus(3, null);
        Assert.Empty(_http.Emails);
    }
}
