using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace NotificationService.API.Emails;

public record UserContact(string Email, string DisplayName);

/// <summary>Asks the User service for an address when an email goes out, so that no copy is kept here.</summary>
public class UserContacts(HttpClient http, IConfiguration configuration)
{
    /// <returns>Null when the account no longer exists or is deactivated.</returns>
    public async Task<UserContact?> FindAsync(int userId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/users/{userId}/contact");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateServiceToken());
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<UserContact>(ct);
    }

    private string CreateServiceToken()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            configuration["Jwt:Issuer"], configuration["Jwt:Audience"],
            [new Claim("sub", "0"), new Claim("Role", "Service")],
            expires: DateTime.UtcNow.AddMinutes(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));
    }
}
