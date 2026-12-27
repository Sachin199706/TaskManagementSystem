using TaskService.Application.Admin;
using TaskService.Application.Tasks;
using TaskService.Application.Tasks.Queries;
using TaskService.Domain.Entities;

namespace TaskService.Application.Common.Interfaces;

/// <summary>
/// Everyone works on tasks they created or are assigned to, and on the direct subtasks of those.
/// Admins see all tasks. A task the current user may not see is treated as not found.
/// </summary>
public interface ITaskRepository
{
    /// <exception cref="Exceptions.NotFoundException">It does not exist or the user may not see it.</exception>
    Task<TaskItem> GetAsync(int id, CancellationToken ct);

    /// <summary>Does not check access again, because handing a task on can take it out of the user's own view.</summary>
    Task<TaskDetailDto> ToDetailAsync(TaskItem task, CancellationToken ct);
    Task<PagedResult<TaskSummaryDto>> SearchAsync(SearchTasksQuery query, CancellationToken ct);
    Task<MyTaskSummaryDto> GetMySummaryAsync(DateOnly today, CancellationToken ct);
    Task<List<TaskSummaryDto>> GetSubtasksAsync(int parentId, CancellationToken ct);
    void Add(TaskItem task);

    /// <summary>Deletes the task and every subtask below it.</summary>
    Task DeleteTreeAsync(TaskItem task, int userId, CancellationToken ct);

    Task<List<CommentDto>> GetCommentsAsync(int taskId, CancellationToken ct);
    void Add(Comment comment);

    Task SubscribeAsync(int taskId, int userId, CancellationToken ct);
    Task UnsubscribeAsync(int taskId, int userId, CancellationToken ct);

    /// <summary>The creator, the assignee and everyone who subscribed.</summary>
    Task<List<int>> GetFollowerIdsAsync(int taskId, CancellationToken ct);

    Task<List<ChangeLogDto>> GetHistoryAsync(int taskId, CancellationToken ct);
    Task<PagedResult<ChangeLogDto>> GetAuditLogsAsync(GetAuditLogsQuery query, CancellationToken ct);
    void Add(TaskChangeLog log);
    Task<AdminMetricsDto> GetMetricsAsync(DateOnly today, CancellationToken ct);

    /// <summary>Saves the changes and publishes the task events in one transaction.</summary>
    /// <exception cref="Exceptions.ConflictException">Someone else changed the task first.</exception>
    Task SaveChangesAsync(CancellationToken ct);
}
