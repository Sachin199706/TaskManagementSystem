using FluentValidation;
using MediatR;
using UserService.Application.Common.Exceptions;
using UserService.Application.Common.Interfaces;
using UserService.Domain.Enums;

namespace UserService.Application.Users;

public record ChangeUserRoleCommand(int UserId, string Role, int CurrentUserId) : IRequest;

public class ChangeUserRoleCommandValidator : AbstractValidator<ChangeUserRoleCommand>
{
    public ChangeUserRoleCommandValidator() =>
        RuleFor(x => x.Role).Must(r => Enum.GetNames<UserRole>().Contains(r))
            .WithMessage("Role must be User or Admin.");
}

public class ChangeUserRoleCommandHandler(IUserRepository users) : IRequestHandler<ChangeUserRoleCommand>
{
    public async Task Handle(ChangeUserRoleCommand cmd, CancellationToken ct)
    {
        // Keeps at least one admin in the system
        if (cmd.UserId == cmd.CurrentUserId)
            throw new ConflictException("You cannot change your own role.");

        var user = await users.GetByIdAsync(cmd.UserId, ct)
            ?? throw new NotFoundException($"User {cmd.UserId} was not found.");
        user.ChangeRole(Enum.Parse<UserRole>(cmd.Role));
        await users.SaveChangesAsync(ct);
    }
}
