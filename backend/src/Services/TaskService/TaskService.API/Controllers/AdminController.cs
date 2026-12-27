using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TaskService.API.Health;
using TaskService.Application.Admin;
using TaskService.Application.Common;
using TaskService.Application.Tasks;

namespace TaskService.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController(ISender sender, HealthCheckService health) : ControllerBase
{
    [HttpGet("metrics")]
    public async Task<ActionResult<AdminMetricsDto>> GetMetrics(CancellationToken ct) =>
        Ok(await sender.Send(new GetAdminMetricsQuery(), ct));

    [HttpGet("health")]
    public async Task<ActionResult<IEnumerable<HealthItemDto>>> GetHealth(CancellationToken ct)
    {
        var report = await health.CheckHealthAsync(check => check.Tags.Contains(SystemHealth.Tag), ct);
        return Ok(report.Entries.OrderBy(e => e.Key)
            .Select(e => new HealthItemDto(e.Key, e.Value.Status == HealthStatus.Healthy)));
    }

    [HttpGet("audit-logs")]
    public async Task<ActionResult<PagedResult<ChangeLogDto>>> GetAuditLogs(
        CancellationToken ct, int page = 1, int pageSize = 20, string? changeType = null) =>
        Ok(await sender.Send(new GetAuditLogsQuery(page, pageSize, changeType), ct));
}
