using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NotificationService.API.Data;

namespace NotificationService.API.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController(NotificationDbContext db) : ControllerBase
{
    private const int ShownInBell = 50;

    private IQueryable<Notification> Mine()
    {
        var userId = int.Parse(User.FindFirst("sub")!.Value);
        return db.Notifications.Where(n => n.UserId == userId);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<NotificationDto>>> GetLatest(CancellationToken ct)
    {
        var latest = await Mine().AsNoTracking().OrderByDescending(n => n.Id).Take(ShownInBell).ToListAsync(ct);
        return Ok(latest.Select(n => n.ToDto()));
    }

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        await Mine().Where(n => n.Id == id).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
        return NoContent();
    }

    [HttpPut("read")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await Mine().Where(n => !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        await Mine().ExecuteDeleteAsync(ct);
        return NoContent();
    }
}
