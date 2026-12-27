using BuildingBlocks.Messaging;
using FluentValidation;
using MediatR;
using TaskService.Application.Common.Interfaces;
using TaskService.Application.Tasks.Events;
using TaskService.Domain.Entities;

namespace TaskService.Application.Tasks.Commands;

public record AddCommentCommand(int TaskId, string Content) : IRequest<CommentDto>;

public class AddCommentCommandValidator : AbstractValidator<AddCommentCommand>
{
    public AddCommentCommandValidator() => RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
}

public class AddCommentCommandHandler(ITaskRepository tasks, ICurrentUser user, TaskNotifier notifier)
    : IRequestHandler<AddCommentCommand, CommentDto>
{
    public async Task<CommentDto> Handle(AddCommentCommand cmd, CancellationToken ct)
    {
        var task = await tasks.GetAsync(cmd.TaskId, ct);
        var comment = new Comment(cmd.TaskId, user.Id, cmd.Content.Trim());
        tasks.Add(comment);
        await notifier.AnnounceAsync(task, TaskActivityType.Comment, ct);
        await tasks.SaveChangesAsync(ct);
        return new CommentDto(comment.Id, comment.TaskId, comment.UserId, comment.Content, comment.CreatedAt);
    }
}

/// <summary>Subscribing twice, or leaving without a subscription, is not an error.</summary>
public record SetSubscriptionCommand(int TaskId, bool Subscribed) : IRequest;

public class SetSubscriptionCommandHandler(ITaskRepository tasks, ICurrentUser user)
    : IRequestHandler<SetSubscriptionCommand>
{
    public async Task Handle(SetSubscriptionCommand cmd, CancellationToken ct)
    {
        await tasks.GetAsync(cmd.TaskId, ct);
        if (cmd.Subscribed) await tasks.SubscribeAsync(cmd.TaskId, user.Id, ct);
        else await tasks.UnsubscribeAsync(cmd.TaskId, user.Id, ct);
    }
}
