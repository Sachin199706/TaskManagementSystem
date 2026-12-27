using TaskService.Domain.Enums;

namespace TaskService.Application.Tasks;

public record TaskSummaryDto(
    int Id, string Title, Priority Priority, TaskItemStatus Status, DateOnly DueDate, int? AssigneeId, int SubtaskCount)
{
    public bool HasSubtasks => SubtaskCount > 0;
}

public record TaskDetailDto(
    int Id, string Title, string Description, DateOnly DueDate, Priority Priority, TaskItemStatus Status,
    int CreatorId, int? AssigneeId, int? ParentTaskId, DateTime CreatedAt, DateTime UpdatedAt,
    List<string> Tags, bool IsSubscribed, List<TaskSummaryDto> Subtasks);

public record MyTaskSummaryDto(int Total, int InProgress, int InReview, int Overdue);

public record CommentDto(int Id, int TaskId, int UserId, string Content, DateTime CreatedAt);

public record ChangeLogDto(
    int Id, int TaskId, int UserId, string ChangeType, string? OldValue, string? NewValue, DateTime Timestamp);

/// <summary>The task form, used to create a task, add a subtask and edit.</summary>
public record TaskInput(string Title, string? Description, DateOnly DueDate, Priority Priority, List<string>? Tags);
