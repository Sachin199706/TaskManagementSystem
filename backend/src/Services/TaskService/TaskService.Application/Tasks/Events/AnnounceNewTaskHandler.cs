using BuildingBlocks.Messaging;
using MediatR;
using TaskService.Domain.Enums;
using TaskService.Domain.Events;

namespace TaskService.Application.Tasks.Events;

/// <summary>
/// A new task has no id until it is saved, so it is announced from the event that follows the save.
/// The command handlers announce everything else.
/// </summary>
public class AnnounceNewTaskHandler(TaskNotifier notifier) : INotificationHandler<TaskChangedEvent>
{
    public Task Handle(TaskChangedEvent e, CancellationToken ct) =>
        e.ChangeType == ChangeType.Created
            ? notifier.AnnounceAsync(e.Task, TaskActivityType.Created, ct)
            : Task.CompletedTask;
}
