namespace TaskService.Domain.Enums;

/// <summary>Not called TaskStatus, because .NET already has System.Threading.Tasks.TaskStatus.</summary>
public enum TaskItemStatus
{
    Todo = 1,
    InProgress = 2,
    Review = 3,
    Completed = 4,
    Cancelled = 5
}
