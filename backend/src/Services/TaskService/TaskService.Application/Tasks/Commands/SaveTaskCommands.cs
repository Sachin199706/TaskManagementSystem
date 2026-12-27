using BuildingBlocks.Messaging;
using FluentValidation;
using MediatR;
using TaskService.Application.Common.Interfaces;
using TaskService.Application.Tasks.Events;
using TaskService.Domain.Entities;

namespace TaskService.Application.Tasks.Commands;

/// <summary>Creates a task, or a subtask when ParentTaskId is set.</summary>
public record CreateTaskCommand(TaskInput Input, int? ParentTaskId = null) : IRequest<TaskDetailDto>;

public class CreateTaskCommandValidator : AbstractValidator<CreateTaskCommand>
{
    public CreateTaskCommandValidator() => RuleFor(x => x.Input).SetValidator(new TaskInputValidator());
}

public class CreateTaskCommandHandler(ITaskRepository tasks, ICurrentUser user)
    : IRequestHandler<CreateTaskCommand, TaskDetailDto>
{
    public async Task<TaskDetailDto> Handle(CreateTaskCommand cmd, CancellationToken ct)
    {
        if (cmd.ParentTaskId is { } parentId) await tasks.GetAsync(parentId, ct);

        var input = cmd.Input;
        var task = new TaskItem(input.Title.Trim(), input.Description ?? "", input.DueDate, input.Priority,
            input.Tags ?? [], user.Id, cmd.ParentTaskId);
        tasks.Add(task);
        await tasks.SaveChangesAsync(ct);
        return await tasks.ToDetailAsync(task, ct);
    }
}

public record UpdateTaskCommand(int Id, TaskInput Input) : IRequest<TaskDetailDto>;

public class UpdateTaskCommandValidator : AbstractValidator<UpdateTaskCommand>
{
    public UpdateTaskCommandValidator() => RuleFor(x => x.Input).SetValidator(new TaskInputValidator());
}

public class UpdateTaskCommandHandler(ITaskRepository tasks, ICurrentUser user, TaskNotifier notifier)
    : IRequestHandler<UpdateTaskCommand, TaskDetailDto>
{
    public async Task<TaskDetailDto> Handle(UpdateTaskCommand cmd, CancellationToken ct)
    {
        var task = await tasks.GetAsync(cmd.Id, ct);
        var input = cmd.Input;
        task.Update(input.Title.Trim(), input.Description ?? "", input.DueDate, input.Priority,
            input.Tags ?? [], user.Id);
        if (task.Events.Count > 0) await notifier.AnnounceAsync(task, TaskActivityType.Updated, ct);
        await tasks.SaveChangesAsync(ct);
        return await tasks.ToDetailAsync(task, ct);
    }
}

public record DeleteTaskCommand(int Id) : IRequest;

public class DeleteTaskCommandHandler(ITaskRepository tasks, ICurrentUser user, TaskNotifier notifier)
    : IRequestHandler<DeleteTaskCommand>
{
    public async Task Handle(DeleteTaskCommand cmd, CancellationToken ct)
    {
        var task = await tasks.GetAsync(cmd.Id, ct);
        await notifier.AnnounceAsync(task, TaskActivityType.Deleted, ct);
        await tasks.DeleteTreeAsync(task, user.Id, ct);
        await tasks.SaveChangesAsync(ct);
    }
}
