namespace TaskService.Domain.Enums;

/// <summary>Text values, because the Angular app shows and filters by them.</summary>
public static class ChangeType
{
    public const string Created = "CREATED";
    public const string Updated = "UPDATED";
    public const string StatusChanged = "STATUS_CHANGED";
    public const string Assigned = "ASSIGNED";
    public const string PriorityChanged = "PRIORITY_CHANGED";
    public const string Deleted = "DELETED";

    public static readonly string[] All = [Created, Updated, StatusChanged, Assigned, PriorityChanged, Deleted];
}
