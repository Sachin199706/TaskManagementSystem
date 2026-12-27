using FluentValidation;
using MediatR;
using TaskService.Application.Common;
using TaskService.Application.Common.Behaviors;
using TaskService.Application.Common.Interfaces;
using TaskService.Application.Tasks.Sorting;
using TaskService.Domain.Enums;

namespace TaskService.Application.Tasks.Queries;

public record SearchTasksQuery : IRequest<PagedResult<TaskSummaryDto>>, ICachedQuery
{
    /// <summary>Only tasks the current user created or is assigned to. Matters for admins, who see all tasks.</summary>
    public bool Mine { get; init; }
    public int? AssigneeId { get; init; }
    public int? CreatorId { get; init; }
    public Priority? Priority { get; init; }
    public TaskItemStatus? Status { get; init; }
    public DateOnly? DueDateFrom { get; init; }
    public DateOnly? DueDateTo { get; init; }
    public bool? HasSubtasks { get; init; }
    /// <summary>Text to find in the title or the description.</summary>
    public string? TitleContains { get; init; }
    public string SortBy { get; init; } = "priority";
    public string SortDirection { get; init; } = "desc";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    /// <summary>Not for text, because Elasticsearch learns about a change a few seconds after the cache is cleared.</summary>
    public bool UseCache => string.IsNullOrWhiteSpace(TitleContains);
}

public class SearchTasksQueryValidator : AbstractValidator<SearchTasksQuery>
{
    public SearchTasksQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 1_000_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.SortDirection).Must(d => d is "asc" or "desc").WithMessage("Sort direction must be asc or desc.");
        RuleFor(x => x.SortBy).Must(TaskSorting.IsKnown)
            .WithMessage($"Sort by must be one of: {string.Join(", ", TaskSorting.Names)}.");
    }
}

public class SearchTasksQueryHandler(ITaskRepository tasks)
    : IRequestHandler<SearchTasksQuery, PagedResult<TaskSummaryDto>>
{
    public Task<PagedResult<TaskSummaryDto>> Handle(SearchTasksQuery query, CancellationToken ct) =>
        tasks.SearchAsync(query, ct);
}
