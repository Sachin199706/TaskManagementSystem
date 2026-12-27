using UserService.Application.Common.Interfaces;
using UserService.Domain.Entities;

namespace UserService.Application.Auth;

/// <summary>Creates the access and refresh token pair returned by login, register and refresh.</summary>
public class SessionIssuer(ITokenService tokens, IRefreshTokenRepository refreshTokens)
{
    public async Task<AuthResponse> IssueAsync(User user, CancellationToken ct)
    {
        var (refreshToken, hash, expiresAt) = tokens.CreateRefreshToken();
        await refreshTokens.AddAsync(new RefreshToken(user.Id, hash, expiresAt), ct);

        return new AuthResponse(
            tokens.CreateAccessToken(user), refreshToken,
            user.Id, user.Username, user.Email, user.DisplayName, user.Role.ToString());
    }
}
