using MediatR;
using TaskService.Application.Common.Behaviors;
using TaskService.Application.Common.Interfaces;

namespace TaskService.Application.Tasks.Queries;

public record GetTaskByIdQuery(int Id) : IRequest<TaskDetailDto>, ICachedQuery
{
    public bool UseCache => true;
}

public class GetTaskByIdQueryHandler(ITaskRepository tasks) : IRequestHandler<GetTaskByIdQuery, TaskDetailDto>
{
    public async Task<TaskDetailDto> Handle(GetTaskByIdQuery query, CancellationToken ct) =>
        await tasks.ToDetailAsync(await tasks.GetAsync(query.Id, ct), ct);
}

/// <param name="Today">The date where the user is, which can differ from the server's.</param>
public record GetMyTaskSummaryQuery(DateOnly? Today) : IRequest<MyTaskSummaryDto>;

public class GetMyTaskSummaryQueryHandler(ITaskRepository tasks)
    : IRequestHandler<GetMyTaskSummaryQuery, MyTaskSummaryDto>
{
    public Task<MyTaskSummaryDto> Handle(GetMyTaskSummaryQuery query, CancellationToken ct) =>
        tasks.GetMySummaryAsync(query.Today ?? DateOnly.FromDateTime(DateTime.UtcNow), ct);
}

public record GetSubtasksQuery(int TaskId) : IRequest<List<TaskSummaryDto>>;

public class GetSubtasksQueryHandler(ITaskRepository tasks) : IRequestHandler<GetSubtasksQuery, List<TaskSummaryDto>>
{
    public async Task<List<TaskSummaryDto>> Handle(GetSubtasksQuery query, CancellationToken ct)
    {
        await tasks.GetAsync(query.TaskId, ct);
        return await tasks.GetSubtasksAsync(query.TaskId, ct);
    }
}

public record GetTaskCommentsQuery(int TaskId) : IRequest<List<CommentDto>>;

public class GetTaskCommentsQueryHandler(ITaskRepository tasks) : IRequestHandler<GetTaskCommentsQuery, List<CommentDto>>
{
    public async Task<List<CommentDto>> Handle(GetTaskCommentsQuery query, CancellationToken ct)
    {
        await tasks.GetAsync(query.TaskId, ct);
        return await tasks.GetCommentsAsync(query.TaskId, ct);
    }
}

public record GetTaskHistoryQuery(int TaskId) : IRequest<List<ChangeLogDto>>;

public class GetTaskHistoryQueryHandler(ITaskRepository tasks) : IRequestHandler<GetTaskHistoryQuery, List<ChangeLogDto>>
{
    public async Task<List<ChangeLogDto>> Handle(GetTaskHistoryQuery query, CancellationToken ct)
    {
        await tasks.GetAsync(query.TaskId, ct);
        return await tasks.GetHistoryAsync(query.TaskId, ct);
    }
}
