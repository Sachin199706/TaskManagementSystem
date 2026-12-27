using Microsoft.AspNetCore.Identity;
using UserService.Application.Common.Interfaces;

namespace UserService.Infrastructure.Security;

public class PasswordService : IPasswordService
{
    // The ASP.NET Core Identity hasher (salted PBKDF2). It does not use the user argument.
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object NoUser = new();
    private static readonly string UnknownUserHash = Hasher.HashPassword(NoUser, Guid.NewGuid().ToString());

    public string Hash(string password) => Hasher.HashPassword(NoUser, password);

    public bool Verify(string? passwordHash, string password)
    {
        var result = Hasher.VerifyHashedPassword(NoUser, passwordHash ?? UnknownUserHash, password);
        return passwordHash is not null && result != PasswordVerificationResult.Failed;
    }
}
