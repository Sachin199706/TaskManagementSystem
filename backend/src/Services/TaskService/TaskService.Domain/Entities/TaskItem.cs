using TaskService.Domain.Enums;
using TaskService.Domain.Events;
using TaskService.Domain.States;

namespace TaskService.Domain.Entities;

public class TaskItem
{
    private readonly List<TaskChangedEvent> _events = [];

    public int Id { get; private set; }
    public string Title { get; private set; } = default!;
    public string Description { get; private set; } = default!;
    public DateOnly DueDate { get; private set; }
    public Priority Priority { get; private set; }
    public TaskItemStatus Status { get; private set; }
    public int CreatorId { get; private set; }
    public int? AssigneeId { get; private set; }
    public int? ParentTaskId { get; private set; }
    public List<string> Tags { get; private set; } = [];
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public TaskItem? Parent { get; private set; }
    public List<TaskItem> Subtasks { get; private set; } = [];

    public IReadOnlyList<TaskChangedEvent> Events => _events;

    private TaskItem() { }

    public TaskItem(string title, string description, DateOnly dueDate, Priority priority,
        IEnumerable<string> tags, int creatorId, int? parentTaskId = null)
    {
        Title = title;
        Description = description;
        DueDate = dueDate;
        Priority = priority;
        Tags = tags.ToList();
        CreatorId = creatorId;
        ParentTaskId = parentTaskId;
        Status = TaskItemStatus.Todo;
        CreatedAt = UpdatedAt = DateTime.UtcNow;
        Raise(creatorId, ChangeType.Created, null, title);
    }

    public void Update(string title, string description, DateOnly dueDate, Priority priority,
        IEnumerable<string> tags, int userId)
    {
        var newTags = tags.ToList();

        if (Title != title) Raise(userId, ChangeType.Updated, $"Title: {Title}", $"Title: {title}");
        if (Description != description) Raise(userId, ChangeType.Updated, null, "Description edited");
        if (DueDate != dueDate)
            Raise(userId, ChangeType.Updated, $"Due date: {DueDate:yyyy-MM-dd}", $"Due date: {dueDate:yyyy-MM-dd}");
        if (!Tags.SequenceEqual(newTags))
            Raise(userId, ChangeType.Updated, $"Tags: {string.Join(", ", Tags)}", $"Tags: {string.Join(", ", newTags)}");
        if (Priority != priority)
            Raise(userId, ChangeType.PriorityChanged, Priority.ToString(), priority.ToString());

        Title = title;
        Description = description;
        DueDate = dueDate;
        Priority = priority;
        Tags = newTags;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ChangeStatus(TaskItemStatus next, int userId)
    {
        TaskState.For(Status).EnsureCanMoveTo(next);
        Raise(userId, ChangeType.StatusChanged, Status.ToString(), next.ToString());
        Status = next;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Assign(int assigneeId, int userId)
    {
        if (AssigneeId == assigneeId) return;
        Raise(userId, ChangeType.Assigned,
            AssigneeId is null ? null : $"User #{AssigneeId}", $"User #{assigneeId}");
        AssigneeId = assigneeId;
        UpdatedAt = DateTime.UtcNow;
    }

    public void MarkDeleted(int userId) => Raise(userId, ChangeType.Deleted, Title, null);

    public void ClearEvents() => _events.Clear();

    private void Raise(int userId, string changeType, string? oldValue, string? newValue) =>
        _events.Add(new TaskChangedEvent(this, userId, changeType, oldValue, newValue));
}
