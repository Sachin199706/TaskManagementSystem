using UserService.Domain.Enums;

namespace UserService.Domain.Entities;

public class User
{
    public int Id { get; private set; }
    public string Username { get; private set; } = default!;
    public string Email { get; private set; } = default!;
    public string DisplayName { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private User() { }

    public User(string username, string email, string displayName, string passwordHash, UserRole role = UserRole.User)
    {
        Username = username;
        Email = email;
        DisplayName = displayName;
        PasswordHash = passwordHash;
        Role = role;
        IsActive = true;
        CreatedAt = DateTime.UtcNow;
    }

    public void ChangeRole(UserRole role) => Role = role;

    public void Deactivate() => IsActive = false;
}
