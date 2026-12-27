using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace NotificationService.API.Hubs;

/// <summary>
/// Sends "Notification" to a person and "TaskChanged" to everyone who has that task open. TaskChanged
/// holds only the id: the page then loads the task from the API, which checks access.
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
    public const string Admins = "admins";
    public static string TaskGroup(int taskId) => $"task-{taskId}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User!.IsInRole("Admin")) await Groups.AddToGroupAsync(Context.ConnectionId, Admins);
        await base.OnConnectedAsync();
    }

    public Task JoinTaskGroup(int taskId) => Groups.AddToGroupAsync(Context.ConnectionId, TaskGroup(taskId));

    public Task LeaveTaskGroup(int taskId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, TaskGroup(taskId));
}

/// <summary>Finds a person's connections by the user id in the token.</summary>
public class SubjectUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User.FindFirst("sub")?.Value;
}
