using TaskService.Domain.Enums;

namespace TaskService.Domain.States;

/// <summary>State pattern: each status has a class that knows which statuses may follow it.</summary>
public abstract class TaskState
{
    protected abstract TaskItemStatus Status { get; }
    protected abstract TaskItemStatus[] Allowed { get; }

    public void EnsureCanMoveTo(TaskItemStatus next)
    {
        if (!Allowed.Contains(next)) throw new InvalidStateTransitionException(Status, next);
    }

    public static TaskState For(TaskItemStatus status) => status switch
    {
        TaskItemStatus.Todo => new TodoState(),
        TaskItemStatus.InProgress => new InProgressState(),
        TaskItemStatus.Review => new ReviewState(),
        TaskItemStatus.Completed => new CompletedState(),
        TaskItemStatus.Cancelled => new CancelledState(),
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}

public class TodoState : TaskState
{
    protected override TaskItemStatus Status => TaskItemStatus.Todo;
    protected override TaskItemStatus[] Allowed => [TaskItemStatus.InProgress, TaskItemStatus.Cancelled];
}

public class InProgressState : TaskState
{
    protected override TaskItemStatus Status => TaskItemStatus.InProgress;
    protected override TaskItemStatus[] Allowed => [TaskItemStatus.Review, TaskItemStatus.Cancelled];
}

public class ReviewState : TaskState
{
    protected override TaskItemStatus Status => TaskItemStatus.Review;
    protected override TaskItemStatus[] Allowed => [TaskItemStatus.Completed, TaskItemStatus.InProgress];
}

public class CompletedState : TaskState
{
    protected override TaskItemStatus Status => TaskItemStatus.Completed;
    protected override TaskItemStatus[] Allowed => [TaskItemStatus.InProgress];
}

public class CancelledState : TaskState
{
    protected override TaskItemStatus Status => TaskItemStatus.Cancelled;
    protected override TaskItemStatus[] Allowed => [TaskItemStatus.Todo];
}

public class InvalidStateTransitionException(TaskItemStatus from, TaskItemStatus to)
    : Exception($"A task cannot move from {from} to {to}.");
