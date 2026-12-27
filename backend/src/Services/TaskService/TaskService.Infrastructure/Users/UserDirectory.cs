using System.Net;
using TaskService.Application.Common.Exceptions;
using TaskService.Application.Common.Interfaces;

namespace TaskService.Infrastructure.Users;

public class UserDirectory(HttpClient http) : IUserDirectory
{
    public async Task<bool> IsActiveUserAsync(int userId, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync($"api/users/{userId}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return false;
            response.EnsureSuccessStatusCode();
            return true;
        }
        catch (Exception e) when (e is HttpRequestException
            || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new ServiceUnavailableException("The user could not be checked. Try again in a moment.", e);
        }
    }
}
