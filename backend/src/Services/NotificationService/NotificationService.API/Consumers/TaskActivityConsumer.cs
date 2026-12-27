using System.Text.RegularExpressions;
using BuildingBlocks.Messaging;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using NotificationService.API.Data;
using NotificationService.API.Hubs;

namespace NotificationService.API.Consumers;

public partial class TaskActivityConsumer(NotificationDbContext db, IHubContext<NotificationHub> hub)
    : IConsumer<TaskActivity>
{
    public async Task Consume(ConsumeContext<TaskActivity> context)
    {
        var activity = context.Message;
        var ct = context.CancellationToken;
        var messageId = context.MessageId ?? throw new InvalidOperationException("The message has no id.");
        if (await db.Notifications.AnyAsync(n => n.MessageId == messageId, ct)) return;

        var now = DateTime.UtcNow;
        var notifications = activity.RecipientIds.Select(userId => new Notification
        {
            MessageId = messageId,
            UserId = userId,
            Type = activity.Type,
            Message = Describe(activity, userId),
            TaskId = activity.Type == TaskActivityType.Deleted ? null : activity.TaskId,
            CreatedAt = now
        }).ToList();
        db.Notifications.AddRange(notifications);
        await db.SaveChangesAsync(ct);

        foreach (var n in notifications)
            await hub.Clients.User(n.UserId.ToString()).SendAsync("Notification", n.ToDto(), ct);

        if (activity.Type == TaskActivityType.Created)
            await hub.Clients.Group(NotificationHub.Admins).SendAsync("Notification", new NotificationDto(
                null, "AdminAlert", $"[Admin] New task \"{activity.TaskTitle}\"", activity.TaskId, now, false), ct);

        await hub.Clients.Group(NotificationHub.TaskGroup(activity.TaskId))
            .SendAsync("TaskChanged", activity.TaskId, ct);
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
