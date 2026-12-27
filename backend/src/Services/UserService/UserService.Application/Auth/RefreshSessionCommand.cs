using FluentValidation;
using MediatR;
using UserService.Application.Common.Exceptions;
using UserService.Application.Common.Interfaces;

namespace UserService.Application.Auth;

public record RefreshSessionCommand(string RefreshToken) : IRequest<AuthResponse>;

public class RefreshSessionCommandValidator : AbstractValidator<RefreshSessionCommand>
{
    public RefreshSessionCommandValidator() => RuleFor(x => x.RefreshToken).NotEmpty();
}

public class RefreshSessionCommandHandler(
    IUserRepository users, IRefreshTokenRepository refreshTokens, ITokenService tokens, SessionIssuer sessions)
    : IRequestHandler<RefreshSessionCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RefreshSessionCommand cmd, CancellationToken ct)
    {
        var userId = await refreshTokens.ConsumeAsync(tokens.HashRefreshToken(cmd.RefreshToken), ct);
        var user = userId is null ? null : await users.GetByIdAsync(userId.Value, ct);

        if (user is not { IsActive: true })
            throw new AuthenticationFailedException("Your session has expired. Please sign in again.");

        return await sessions.IssueAsync(user, ct);
    }
}
