using FluentValidation;
using MediatR;
using UserService.Application.Common.Exceptions;
using UserService.Application.Common.Interfaces;

namespace UserService.Application.Auth;

public record LoginCommand(string Username, string Password) : IRequest<AuthResponse>;

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty();
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public class LoginCommandHandler(
    IUserRepository users, IPasswordService passwords, SessionIssuer sessions)
    : IRequestHandler<LoginCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(LoginCommand cmd, CancellationToken ct)
    {
        var user = await users.GetByUsernameAsync(cmd.Username, ct);

        // One message for every failure, so that it does not reveal which usernames exist
        if (!passwords.Verify(user?.PasswordHash, cmd.Password) || user is not { IsActive: true })
            throw new AuthenticationFailedException("Invalid username or password.");

        return await sessions.IssueAsync(user, ct);
    }
}
