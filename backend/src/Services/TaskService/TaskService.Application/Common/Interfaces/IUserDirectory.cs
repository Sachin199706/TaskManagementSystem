namespace TaskService.Application.Common.Interfaces;

/// <summary>Asks the User service about people, since this service only stores their ids.</summary>
public interface IUserDirectory
{
    /// <exception cref="Exceptions.ServiceUnavailableException">The User service did not answer.</exception>
    Task<bool> IsActiveUserAsync(int userId, CancellationToken ct);
}
