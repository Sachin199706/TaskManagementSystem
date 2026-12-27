using UserService.Domain.Entities;

namespace UserService.Application.Common.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(int id, CancellationToken ct);
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct);
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct);
    Task<(IReadOnlyList<User> Items, int Total)> GetPageAsync(int page, int pageSize, CancellationToken ct);

    /// <exception cref="Exceptions.ConflictException">The username or email is already taken.</exception>
    Task AddAsync(User user, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
