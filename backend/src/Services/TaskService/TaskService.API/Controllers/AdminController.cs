using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskService.Application.Admin;
using TaskService.Application.Common;
using TaskService.Application.Tasks;

namespace TaskService.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(ISender sender) : ControllerBase
{
    [HttpGet("metrics")]
    public async Task<ActionResult<AdminMetricsDto>> GetMetrics(CancellationToken ct) =>
        Ok(await sender.Send(new GetAdminMetricsQuery(), ct));

    [HttpGet("audit-logs")]
    public async Task<ActionResult<PagedResult<ChangeLogDto>>> GetAuditLogs(
        CancellationToken ct, int page = 1, int pageSize = 20, string? changeType = null) =>
        Ok(await sender.Send(new GetAuditLogsQuery(page, pageSize, changeType), ct));
}
