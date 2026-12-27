using System.Text.RegularExpressions;
using BuildingBlocks.Messaging;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NotificationService.API.Data;
using NotificationService.API.Emails;
using NotificationService.API.Hubs;

namespace NotificationService.API.Consumers;

public partial class TaskActivityConsumer(
    NotificationDbContext db, IHubContext<NotificationHub> hub, IOptions<EmailOptions> emails)
    : IConsumer<TaskActivity>
{
    private static readonly string[] EmailedTypes =
        [TaskActivityType.Created, TaskActivityType.Assigned, TaskActivityType.StatusChanged, TaskActivityType.Comment];

    public async Task Consume(ConsumeContext<TaskActivity> context)
    {
        var activity = context.Message;
        var ct = context.CancellationToken;
        var messageId = context.MessageId ?? throw new InvalidOperationException("The message has no id.");
        var stored = await db.Notifications.Where(n => n.MessageId == messageId).ToListAsync(ct);
        if (stored.Count > 0)
        {
            // A second delivery: the first one may have stopped before it queued the emails
            await QueueEmails(stored);
            return;
        }

        var now = DateTime.UtcNow;
        var sendEmails = emails.Value.Enabled && EmailedTypes.Contains(activity.Type);
        var notifications = activity.RecipientIds.Select(userId => new Notification
        {
            MessageId = messageId,
            UserId = userId,
            Type = activity.Type,
            Message = Describe(activity, userId),
            TaskId = activity.Type == TaskActivityType.Deleted ? null : activity.TaskId,
            CreatedAt = now,
            EmailStatus = sendEmails ? EmailStatus.Pending : null
        }).ToList();
        db.Notifications.AddRange(notifications);
        await db.SaveChangesAsync(ct);
        await QueueEmails(notifications);

        foreach (var n in notifications)
            await hub.Clients.User(n.UserId.ToString()).SendAsync("Notification", n.ToDto(), ct);

        if (activity.Type == TaskActivityType.Created)
            await hub.Clients.Group(NotificationHub.Admins).SendAsync("Notification", new NotificationDto(
                null, "AdminAlert", $"[Admin] New task \"{activity.TaskTitle}\"", activity.TaskId, now, false), ct);

        await hub.Clients.Group(NotificationHub.TaskGroup(activity.TaskId))
            .SendAsync("TaskChanged", activity.TaskId, ct);

        async Task QueueEmails(IEnumerable<Notification> list)
        {
            foreach (var n in list.Where(n => n.EmailStatus == EmailStatus.Pending))
                await context.Publish(new SendEmail(n.Id), ct);
        }
    }

    private static string Describe(TaskActivity a, int recipientId) => a.Type switch
    {
        TaskActivityType.Created => $"New subtask \"{a.TaskTitle}\"",
        TaskActivityType.Assigned when a.Detail == recipientId.ToString() => $"You were assigned \"{a.TaskTitle}\"",
        TaskActivityType.Assigned => $"\"{a.TaskTitle}\" was assigned to user #{a.Detail}",
        TaskActivityType.StatusChanged => $"\"{a.TaskTitle}\" moved to {SplitWords().Replace(a.Detail ?? "", " $1")}",
        TaskActivityType.Comment => $"New comment on \"{a.TaskTitle}\"",
        TaskActivityType.Deleted => $"\"{a.TaskTitle}\" was deleted",
        _ => $"\"{a.TaskTitle}\" was edited"
    };

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex SplitWords();
}
