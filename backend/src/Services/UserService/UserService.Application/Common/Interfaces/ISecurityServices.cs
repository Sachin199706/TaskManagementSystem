using UserService.Domain.Entities;

namespace UserService.Application.Common.Interfaces;

public interface IPasswordService
{
    string Hash(string password);

    /// <summary>Pass a null hash for an unknown user: the check then fails in the same time as a real one.</summary>
    bool Verify(string? passwordHash, string password);
}

public interface ITokenService
{
    string CreateAccessToken(User user);
    (string Token, string Hash, DateTime ExpiresAt) CreateRefreshToken();
    string HashRefreshToken(string token);
}
