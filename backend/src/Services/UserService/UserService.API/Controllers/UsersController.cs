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
[Authorize(Roles = "Admin")]
public class UsersController(ISender sender) : ControllerBase
{
    private int CurrentUserId => int.Parse(User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);

    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> GetAll(
        CancellationToken ct, int page = 1, int pageSize = 10) =>
        Ok(await sender.Send(new GetUsersQuery(page, pageSize), ct));

    [HttpPut("{id:int}/role")]
    public async Task<IActionResult> ChangeRole(int id, ChangeRoleRequest request, CancellationToken ct)
    {
        await sender.Send(new ChangeUserRoleCommand(id, request.Role, CurrentUserId), ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Deactivate(int id, CancellationToken ct)
    {
        await sender.Send(new DeactivateUserCommand(id, CurrentUserId), ct);
        return NoContent();
    }
}
