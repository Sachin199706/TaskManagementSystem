namespace UserService.Application.Auth;

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    int UserId,
    string Username,
    string Email,
    string DisplayName,
    string Role);
