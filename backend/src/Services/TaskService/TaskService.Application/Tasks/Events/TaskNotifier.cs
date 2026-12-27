using BuildingBlocks.Messaging;
using MassTransit;
using TaskService.Application.Common.Interfaces;
using TaskService.Domain.Entities;

namespace TaskService.Application.Tasks.Events;

/// <summary>
/// Announces task activity to other services. The message is stored with the next SaveChanges and sent
/// to RabbitMQ afterwards, so it is neither lost nor sent for a change that failed.
/// </summary>
public class TaskNotifier(ITaskRepository tasks, IPublishEndpoint bus, ICurrentUser user)
{
    public async Task AnnounceAsync(TaskItem task, string type, CancellationToken ct, string? detail = null)
    {
        // Nobody follows a new task yet, but the people on its parent care about a new subtask
        var followedId = type == TaskActivityType.Created ? task.ParentTaskId : task.Id;
        var recipients = followedId is null ? [] : await tasks.GetFollowerIdsAsync(followedId.Value, ct);

        // The database still has the old assignee at this point
        if (task.AssigneeId is { } assignee) recipients.Add(assignee);

        await bus.Publish(new TaskActivity(task.Id, task.Title, user.Id, type, detail,
            recipients.Where(id => id != user.Id).Distinct().ToArray()), ct);
    }
}
