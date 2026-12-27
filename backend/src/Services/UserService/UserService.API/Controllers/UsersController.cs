using System.IdentityModel.Tokens.Jwt;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserService.Application.Common;
using UserService.Application.Users;

namespace UserService.API.Controllers;

public record ChangeRoleRequest(string Role);

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController(ISender sender) : ControllerBase
{
    private int CurrentUserId => int.Parse(User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<PagedResult<UserDto>>> GetAll(
        CancellationToken ct, int page = 1, int pageSize = 10) =>
        Ok(await sender.Send(new GetUsersQuery(page, pageSize), ct));

    /// <summary>Open to every signed-in user, and to other services, so it leaves out private details.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserSummaryDto>> GetById(int id, CancellationToken ct) =>
        Ok(await sender.Send(new GetActiveUserQuery(id), ct));

    /// <summary>For the Notification service, which signs its own token. No person has the Service role.</summary>
    [HttpGet("{id:int}/contact")]
    [Authorize(Roles = "Service")]
    public async Task<ActionResult<UserContactDto>> GetContact(int id, CancellationToken ct) =>
        Ok(await sender.Send(new GetUserContactQuery(id), ct));

    [HttpPut("{id:int}/role")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ChangeRole(int id, ChangeRoleRequest request, CancellationToken ct)
    {
        await sender.Send(new ChangeUserRoleCommand(id, request.Role, CurrentUserId), ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct)
    {
        await sender.Send(new DeactivateUserCommand(id, CurrentUserId), ct);
        return NoContent();
    }
}
