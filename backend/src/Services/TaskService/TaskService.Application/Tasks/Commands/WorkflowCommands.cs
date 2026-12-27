using BuildingBlocks.Messaging;
using FluentValidation;
using MediatR;
using TaskService.Application.Common.Exceptions;
using TaskService.Application.Common.Interfaces;
using TaskService.Application.Tasks.Events;
using TaskService.Domain.Enums;

namespace TaskService.Application.Tasks.Commands;

public record ChangeTaskStatusCommand(int Id, TaskItemStatus NewStatus) : IRequest<TaskDetailDto>;

public class ChangeTaskStatusCommandValidator : AbstractValidator<ChangeTaskStatusCommand>
{
    public ChangeTaskStatusCommandValidator() => RuleFor(x => x.NewStatus).IsInEnum();
}

public class ChangeTaskStatusCommandHandler(ITaskRepository tasks, ICurrentUser user, TaskNotifier notifier)
    : IRequestHandler<ChangeTaskStatusCommand, TaskDetailDto>
{
    public async Task<TaskDetailDto> Handle(ChangeTaskStatusCommand cmd, CancellationToken ct)
    {
        var task = await tasks.GetAsync(cmd.Id, ct);
        task.ChangeStatus(cmd.NewStatus, user.Id);
        await notifier.AnnounceAsync(task, TaskActivityType.StatusChanged, ct, cmd.NewStatus.ToString());
        await tasks.SaveChangesAsync(ct);
        return await tasks.ToDetailAsync(task, ct);
    }
}

public record AssignTaskCommand(int Id, int AssigneeId) : IRequest<TaskDetailDto>;

public class AssignTaskCommandHandler(
    ITaskRepository tasks, ICurrentUser user, IUserDirectory users, TaskNotifier notifier)
    : IRequestHandler<AssignTaskCommand, TaskDetailDto>
{
    public async Task<TaskDetailDto> Handle(AssignTaskCommand cmd, CancellationToken ct)
    {
        var task = await tasks.GetAsync(cmd.Id, ct);
        if (!await users.IsActiveUserAsync(cmd.AssigneeId, ct))
            throw new NotFoundException($"User {cmd.AssigneeId} was not found.");

        task.Assign(cmd.AssigneeId, user.Id);
        if (task.Events.Count > 0)
            await notifier.AnnounceAsync(task, TaskActivityType.Assigned, ct, cmd.AssigneeId.ToString());
        await tasks.SaveChangesAsync(ct);
        return await tasks.ToDetailAsync(task, ct);
    }
}
