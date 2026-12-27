using FluentValidation;
using MediatR;
using UserService.Application.Common.Exceptions;
using UserService.Application.Common.Interfaces;
using UserService.Domain.Entities;

namespace UserService.Application.Auth;

public record RegisterCommand(string Username, string Email, string DisplayName, string Password)
    : IRequest<AuthResponse>;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty().Length(3, 50)
            .Matches("^[A-Za-z0-9._-]*$")
            .WithMessage("Username can only contain letters, numbers, dots, dashes and underscores.");
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Password).NotEmpty().Length(8, 128)
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a number.");
    }
}

public class RegisterCommandHandler(
    IUserRepository users, IPasswordService passwords, SessionIssuer sessions)
    : IRequestHandler<RegisterCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RegisterCommand cmd, CancellationToken ct)
    {
        if (await users.UsernameExistsAsync(cmd.Username, ct))
            throw new ConflictException("Username is already taken.");
        if (await users.EmailExistsAsync(cmd.Email, ct))
            throw new ConflictException("Email is already registered.");

        var user = new User(cmd.Username, cmd.Email, cmd.DisplayName.Trim(), passwords.Hash(cmd.Password));
        await users.AddAsync(user, ct);
        return await sessions.IssueAsync(user, ct);
    }
}
