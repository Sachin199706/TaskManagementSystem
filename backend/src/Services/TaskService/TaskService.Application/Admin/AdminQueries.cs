using FluentValidation;
using MediatR;
using TaskService.Application.Common;
using TaskService.Application.Common.Interfaces;
using TaskService.Application.Tasks;
using TaskService.Domain.Enums;

namespace TaskService.Application.Admin;

public record AdminMetricsDto(
    int TotalTasks, int TodoCount, int InProgressCount, int ReviewCount, int CompletedCount, int CancelledCount,
    int OverdueCount, int UrgentCount);

public record GetAdminMetricsQuery : IRequest<AdminMetricsDto>;

public class GetAdminMetricsQueryHandler(ITaskRepository tasks) : IRequestHandler<GetAdminMetricsQuery, AdminMetricsDto>
{
    public Task<AdminMetricsDto> Handle(GetAdminMetricsQuery query, CancellationToken ct) =>
        tasks.GetMetricsAsync(DateOnly.FromDateTime(DateTime.UtcNow), ct);
}

public record GetAuditLogsQuery(int Page = 1, int PageSize = 20, string? ChangeType = null)
    : IRequest<PagedResult<ChangeLogDto>>;

public class GetAuditLogsQueryValidator : AbstractValidator<GetAuditLogsQuery>
{
    public GetAuditLogsQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ChangeType).Must(t => t is null || ChangeType.All.Contains(t))
            .WithMessage("Unknown change type.");
    }
}

public class GetAuditLogsQueryHandler(ITaskRepository tasks)
    : IRequestHandler<GetAuditLogsQuery, PagedResult<ChangeLogDto>>
{
    public Task<PagedResult<ChangeLogDto>> Handle(GetAuditLogsQuery query, CancellationToken ct) =>
        tasks.GetAuditLogsAsync(query, ct);
}
