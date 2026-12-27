namespace BuildingBlocks.Messaging;

/// <summary>Sent by the Task service when something happens that people may want to know about.</summary>
/// <param name="Type">One of <see cref="TaskActivityType"/>.</param>
/// <param name="Detail">The new status, or the id of the new assignee.</param>
/// <param name="RecipientIds">Who to tell. Never includes the person who did it.</param>
public record TaskActivity(
    int TaskId, string TaskTitle, int ActorId, string Type, string? Detail, int[] RecipientIds);

/// <summary>Text values, because the Angular app picks an icon by them.</summary>
public static class TaskActivityType
{
    public const string Created = "TaskCreated";
    public const string Updated = "Updated";
    public const string StatusChanged = "StatusChanged";
    public const string Assigned = "Assigned";
    public const string Comment = "Comment";
    public const string Deleted = "Deleted";
}
