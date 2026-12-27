using UserService.Domain.Entities;

namespace UserService.Application.Common.Interfaces;

public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshToken token, CancellationToken ct);

    /// <summary>
    /// Atomically revokes a usable token and returns its user id, or null when the token is
    /// unknown, expired or already used. Only one of two concurrent calls can succeed.
    /// </summary>
    Task<int?> ConsumeAsync(string tokenHash, CancellationToken ct);
    Task RevokeAllAsync(int userId, CancellationToken ct);
}
