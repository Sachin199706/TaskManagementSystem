using System.IdentityModel.Tokens.Jwt;
using TaskService.Application.Common.Interfaces;

namespace TaskService.API.Security;

public class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public int Id => int.Parse(http.HttpContext!.User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);
    public bool IsAdmin => http.HttpContext!.User.IsInRole("Admin");
}

/// <summary>Calls other services as the person who made the request.</summary>
public class ForwardTokenHandler(IHttpContextAccessor http) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.TryAddWithoutValidation(
            "Authorization", http.HttpContext!.Request.Headers.Authorization.ToString());
        return base.SendAsync(request, ct);
    }
}
