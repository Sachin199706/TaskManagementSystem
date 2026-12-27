using MediatR;
using UserService.Application.Common.Exceptions;
using UserService.Application.Common.Interfaces;

namespace UserService.Application.Users;

public record DeactivateUserCommand(int UserId, int CurrentUserId) : IRequest;

public class DeactivateUserCommandHandler(IUserRepository users, IRefreshTokenRepository refreshTokens)
    : IRequestHandler<DeactivateUserCommand>
{
    public async Task Handle(DeactivateUserCommand cmd, CancellationToken ct)
    {
        if (cmd.UserId == cmd.CurrentUserId)
            throw new ConflictException("You cannot deactivate your own account.");

        var user = await users.GetByIdAsync(cmd.UserId, ct)
            ?? throw new NotFoundException($"User {cmd.UserId} was not found.");
        user.Deactivate();
        await users.SaveChangesAsync(ct);
        await refreshTokens.RevokeAllAsync(user.Id, ct);
    }
}
