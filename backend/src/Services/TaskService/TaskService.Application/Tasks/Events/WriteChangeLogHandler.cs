using MediatR;
using TaskService.Application.Common.Interfaces;
using TaskService.Domain.Entities;
using TaskService.Domain.Events;

namespace TaskService.Application.Tasks.Events;

/// <summary>Observer pattern: writes the audit log. Other handlers can listen to the same event.</summary>
public class WriteChangeLogHandler(ITaskRepository tasks) : INotificationHandler<TaskChangedEvent>
{
    public Task Handle(TaskChangedEvent e, CancellationToken ct)
    {
        tasks.Add(new TaskChangeLog(e.Task.Id, e.UserId, e.ChangeType, e.OldValue, e.NewValue));
        return Task.CompletedTask;
    }
}
