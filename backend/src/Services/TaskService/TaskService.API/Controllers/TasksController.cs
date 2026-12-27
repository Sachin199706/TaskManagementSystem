using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskService.Application.Common;
using TaskService.Application.Tasks;
using TaskService.Application.Tasks.Commands;
using TaskService.Application.Tasks.Queries;
using TaskService.Domain.Enums;

namespace TaskService.API.Controllers;

public record ChangeStatusRequest(TaskItemStatus NewStatus);
public record AssignRequest(int AssigneeId);
public record CommentRequest(string Content);

[ApiController]
[Route("api/tasks")]
[Authorize]
public class TasksController(ISender sender) : ControllerBase
{
    [HttpGet("search")]
    public async Task<ActionResult<PagedResult<TaskSummaryDto>>> Search(
        [FromQuery] SearchTasksQuery query, CancellationToken ct) => Ok(await sender.Send(query, ct));

    [HttpGet("my-summary")]
    public async Task<ActionResult<MyTaskSummaryDto>> GetMySummary(DateOnly? today, CancellationToken ct) =>
        Ok(await sender.Send(new GetMyTaskSummaryQuery(today), ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskDetailDto>> Get(int id, CancellationToken ct) =>
        Ok(await sender.Send(new GetTaskByIdQuery(id), ct));

    [HttpPost]
    public async Task<ActionResult<TaskDetailDto>> Create(TaskInput input, CancellationToken ct)
    {
        var task = await sender.Send(new CreateTaskCommand(input), ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, task);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskDetailDto>> Update(int id, TaskInput input, CancellationToken ct) =>
        Ok(await sender.Send(new UpdateTaskCommand(id, input), ct));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await sender.Send(new DeleteTaskCommand(id), ct);
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<TaskDetailDto>> ChangeStatus(
        int id, ChangeStatusRequest request, CancellationToken ct) =>
        Ok(await sender.Send(new ChangeTaskStatusCommand(id, request.NewStatus), ct));

    [HttpPost("{id:int}/assign")]
    public async Task<ActionResult<TaskDetailDto>> Assign(int id, AssignRequest request, CancellationToken ct) =>
        Ok(await sender.Send(new AssignTaskCommand(id, request.AssigneeId), ct));

    [HttpGet("{id:int}/subtasks")]
    public async Task<ActionResult<List<TaskSummaryDto>>> GetSubtasks(int id, CancellationToken ct) =>
        Ok(await sender.Send(new GetSubtasksQuery(id), ct));

    [HttpPost("{id:int}/subtasks")]
    public async Task<ActionResult<TaskDetailDto>> AddSubtask(int id, TaskInput input, CancellationToken ct)
    {
        var task = await sender.Send(new CreateTaskCommand(input, id), ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, task);
    }

    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<List<ChangeLogDto>>> GetHistory(int id, CancellationToken ct) =>
        Ok(await sender.Send(new GetTaskHistoryQuery(id), ct));

    [HttpGet("{id:int}/comments")]
    public async Task<ActionResult<List<CommentDto>>> GetComments(int id, CancellationToken ct) =>
        Ok(await sender.Send(new GetTaskCommentsQuery(id), ct));

    [HttpPost("{id:int}/comments")]
    public async Task<ActionResult<CommentDto>> AddComment(int id, CommentRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(new AddCommentCommand(id, request.Content), ct));

    [HttpPost("{id:int}/subscribe")]
    public async Task<IActionResult> Subscribe(int id, CancellationToken ct)
    {
        await sender.Send(new SetSubscriptionCommand(id, true), ct);
        return Ok();
    }

    [HttpDelete("{id:int}/subscribe")]
    public async Task<IActionResult> Unsubscribe(int id, CancellationToken ct)
    {
        await sender.Send(new SetSubscriptionCommand(id, false), ct);
        return NoContent();
    }
}
