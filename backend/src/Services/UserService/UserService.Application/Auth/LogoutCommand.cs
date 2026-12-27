using MediatR;
using UserService.Application.Common.Interfaces;

namespace UserService.Application.Auth;

/// <summary>Holding the refresh token is the proof needed, so sign-out works after the access token expires.</summary>
public record LogoutCommand(string? RefreshToken) : IRequest;

public class LogoutCommandHandler(IRefreshTokenRepository refreshTokens, ITokenService tokens)
    : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand cmd, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(cmd.RefreshToken))
            await refreshTokens.ConsumeAsync(tokens.HashRefreshToken(cmd.RefreshToken), ct);
    }
}
