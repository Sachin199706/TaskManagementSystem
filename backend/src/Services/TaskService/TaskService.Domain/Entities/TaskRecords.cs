namespace TaskService.Domain.Entities;

public class Comment(int taskId, int userId, string content)
{
    public int Id { get; private set; }
    public int TaskId { get; private set; } = taskId;
    public int UserId { get; private set; } = userId;
    public string Content { get; private set; } = content;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
}

/// <summary>Someone who wants to be told about changes to a task.</summary>
public class TaskSubscription(int taskId, int userId)
{
    public int TaskId { get; private set; } = taskId;
    public int UserId { get; private set; } = userId;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
}

/// <summary>One line of the audit log. It stays after the task is deleted.</summary>
public class TaskChangeLog(int taskId, int userId, string changeType, string? oldValue, string? newValue)
{
    public int Id { get; private set; }
    public int TaskId { get; private set; } = taskId;
    public int UserId { get; private set; } = userId;
    public string ChangeType { get; private set; } = changeType;
    public string? OldValue { get; private set; } = oldValue;
    public string? NewValue { get; private set; } = newValue;
    public DateTime Timestamp { get; private set; } = DateTime.UtcNow;
}
