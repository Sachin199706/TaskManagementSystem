using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TaskService.Application.Admin;
using TaskService.Application.Common;
using TaskService.Application.Common.Exceptions;
using TaskService.Application.Common.Interfaces;
using TaskService.Application.Tasks;
using TaskService.Application.Tasks.Queries;
using TaskService.Application.Tasks.Sorting;
using TaskService.Domain.Entities;
using TaskService.Domain.Enums;

namespace TaskService.Infrastructure.Data;

public class TaskRepository(
    TaskDbContext db, ICurrentUser user, IPublisher publisher, IQueryCache cache, ITaskTextSearch textSearch)
    : ITaskRepository
{
    private static readonly Expression<Func<TaskItem, TaskSummaryDto>> ToSummary = t =>
        new TaskSummaryDto(t.Id, t.Title, t.Priority, t.Status, t.DueDate, t.AssigneeId, t.Subtasks.Count);

    private static readonly Expression<Func<TaskChangeLog, ChangeLogDto>> ToLogDto = l =>
        new ChangeLogDto(l.Id, l.TaskId, l.UserId, l.ChangeType, l.OldValue, l.NewValue, l.Timestamp);

    private IQueryable<TaskItem> VisibleTasks()
    {
        if (user.IsAdmin) return db.Tasks;
        var id = user.Id;
        return db.Tasks.Where(t => t.CreatorId == id || t.AssigneeId == id
            || t.Parent!.CreatorId == id || t.Parent.AssigneeId == id);
    }

    private Expression<Func<TaskItem, bool>> IsMine()
    {
        var id = user.Id;
        return t => t.CreatorId == id || t.AssigneeId == id;
    }

    public async Task<TaskItem> GetAsync(int id, CancellationToken ct) =>
        await VisibleTasks().FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException($"Task {id} was not found.");

    public async Task<TaskDetailDto> ToDetailAsync(TaskItem task, CancellationToken ct)
    {
        var subscribed = await db.Subscriptions.AnyAsync(s => s.TaskId == task.Id && s.UserId == user.Id, ct);
        var subtasks = await GetSubtasksAsync(task.Id, ct);
        return new TaskDetailDto(task.Id, task.Title, task.Description, task.DueDate, task.Priority, task.Status,
            task.CreatorId, task.AssigneeId, task.ParentTaskId, task.CreatedAt, task.UpdatedAt, task.Tags,
            subscribed, subtasks);
    }

    public async Task<PagedResult<TaskSummaryDto>> SearchAsync(SearchTasksQuery q, CancellationToken ct)
    {
        var tasks = VisibleTasks().AsNoTracking();
        if (q.Mine) tasks = tasks.Where(IsMine());
        if (q.AssigneeId is { } assignee) tasks = tasks.Where(t => t.AssigneeId == assignee);
        if (q.CreatorId is { } creator) tasks = tasks.Where(t => t.CreatorId == creator);
        if (q.Priority is { } priority) tasks = tasks.Where(t => t.Priority == priority);
        if (q.Status is { } status) tasks = tasks.Where(t => t.Status == status);
        if (q.DueDateFrom is { } from) tasks = tasks.Where(t => t.DueDate >= from);
        if (q.DueDateTo is { } to) tasks = tasks.Where(t => t.DueDate <= to);
        if (q.HasSubtasks is { } has) tasks = tasks.Where(t => t.Subtasks.Any() == has);
        if (!string.IsNullOrWhiteSpace(q.TitleContains))
        {
            var text = q.TitleContains.Trim();
            var ids = await textSearch.FindTaskIdsAsync(text, ct);
            // The title is also searched here, for brand-new tasks and for when Elasticsearch is down
            tasks = tasks.Where(t => t.Title.Contains(text) || ids.Contains(t.Id));
        }

        var total = await tasks.CountAsync(ct);
        var items = await TaskSorting.Get(q.SortBy).Sort(tasks, q.SortDirection == "desc")
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).Select(ToSummary).ToListAsync(ct);
        return new PagedResult<TaskSummaryDto>(items, total, q.Page, q.PageSize);
    }

    public async Task<MyTaskSummaryDto> GetMySummaryAsync(DateOnly today, CancellationToken ct)
    {
        var mine = db.Tasks.Where(IsMine());
        return new MyTaskSummaryDto(
            await mine.CountAsync(ct),
            await mine.CountAsync(t => t.Status == TaskItemStatus.InProgress, ct),
            await mine.CountAsync(t => t.Status == TaskItemStatus.Review, ct),
            await mine.CountAsync(t => t.DueDate < today
                && t.Status != TaskItemStatus.Completed && t.Status != TaskItemStatus.Cancelled, ct));
    }

    public Task<List<TaskSummaryDto>> GetSubtasksAsync(int parentId, CancellationToken ct) =>
        db.Tasks.Where(t => t.ParentTaskId == parentId).OrderBy(t => t.Id).Select(ToSummary).ToListAsync(ct);

    public void Add(TaskItem task) => db.Tasks.Add(task);

    public async Task DeleteTreeAsync(TaskItem task, int userId, CancellationToken ct)
    {
        var level = new List<TaskItem> { task };
        while (level.Count > 0)
        {
            var ids = level.Select(t => t.Id).ToList();
            var children = await db.Tasks.Where(t => ids.Contains(t.ParentTaskId!.Value)).ToListAsync(ct);
            level.ForEach(t => t.MarkDeleted(userId));
            db.Tasks.RemoveRange(level);
            level = children;
        }
    }

    public Task<List<CommentDto>> GetCommentsAsync(int taskId, CancellationToken ct) =>
        db.Comments.Where(c => c.TaskId == taskId).OrderByDescending(c => c.Id)
            .Select(c => new CommentDto(c.Id, c.TaskId, c.UserId, c.Content, c.CreatedAt)).ToListAsync(ct);

    public void Add(Comment comment) => db.Comments.Add(comment);

    public async Task SubscribeAsync(int taskId, int userId, CancellationToken ct)
    {
        if (await IsSubscribed()) return;
        db.Subscriptions.Add(new TaskSubscription(taskId, userId));
        try
        {
            await db.SaveChangesAsync(ct);
            await cache.ClearAsync();
        }
        catch (DbUpdateException)
        {
            // A double click: the other request added it first
            if (!await IsSubscribed()) throw;
        }

        Task<bool> IsSubscribed() => db.Subscriptions.AnyAsync(s => s.TaskId == taskId && s.UserId == userId, ct);
    }

    public async Task UnsubscribeAsync(int taskId, int userId, CancellationToken ct)
    {
        await db.Subscriptions.Where(s => s.TaskId == taskId && s.UserId == userId).ExecuteDeleteAsync(ct);
        await cache.ClearAsync();
    }

    public async Task<List<int>> GetFollowerIdsAsync(int taskId, CancellationToken ct)
    {
        var people = await db.Tasks.Where(t => t.Id == taskId)
            .Select(t => new { t.CreatorId, t.AssigneeId }).SingleAsync(ct);
        var followers = await db.Subscriptions.Where(s => s.TaskId == taskId).Select(s => s.UserId).ToListAsync(ct);
        followers.Add(people.CreatorId);
        if (people.AssigneeId is { } assignee) followers.Add(assignee);
        return followers;
    }

    public Task<List<ChangeLogDto>> GetHistoryAsync(int taskId, CancellationToken ct) =>
        db.ChangeLogs.Where(l => l.TaskId == taskId).OrderByDescending(l => l.Id).Select(ToLogDto).ToListAsync(ct);

    public async Task<PagedResult<ChangeLogDto>> GetAuditLogsAsync(GetAuditLogsQuery q, CancellationToken ct)
    {
        var logs = db.ChangeLogs.Where(l => q.ChangeType == null || l.ChangeType == q.ChangeType);
        var total = await logs.CountAsync(ct);
        var items = await logs.OrderByDescending(l => l.Id)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).Select(ToLogDto).ToListAsync(ct);
        return new PagedResult<ChangeLogDto>(items, total, q.Page, q.PageSize);
    }

    public void Add(TaskChangeLog log) => db.ChangeLogs.Add(log);

    public async Task<AdminMetricsDto> GetMetricsAsync(DateOnly today, CancellationToken ct)
    {
        var byStatus = await db.Tasks.GroupBy(t => t.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var open = db.Tasks.Where(t => t.Status != TaskItemStatus.Completed && t.Status != TaskItemStatus.Cancelled);

        return new AdminMetricsDto(
            byStatus.Values.Sum(),
            Count(TaskItemStatus.Todo), Count(TaskItemStatus.InProgress), Count(TaskItemStatus.Review),
            Count(TaskItemStatus.Completed), Count(TaskItemStatus.Cancelled),
            await open.CountAsync(t => t.DueDate < today, ct),
            await open.CountAsync(t => t.Priority == Priority.Urgent, ct));

        int Count(TaskItemStatus status) => byStatus.GetValueOrDefault(status);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        // Read first, because deleted tasks are no longer tracked after the save
        var tasks = db.ChangeTracker.Entries<TaskItem>().Select(e => e.Entity).ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Someone else changed this task. Reload it and try again.");
        }

        foreach (var e in tasks.SelectMany(t => t.Events).ToList()) await publisher.Publish(e, ct);
        tasks.ForEach(t => t.ClearEvents());

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await cache.ClearAsync();
    }
}
