using MediatR;
using TaskService.Domain.Entities;

namespace TaskService.Domain.Events;

/// <summary>Holds the task itself, because a new task has no id until it has been saved.</summary>
public record TaskChangedEvent(TaskItem Task, int UserId, string ChangeType, string? OldValue, string? NewValue)
    : INotification;
