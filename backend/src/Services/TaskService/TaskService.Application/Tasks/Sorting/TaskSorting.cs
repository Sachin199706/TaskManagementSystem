using System.Linq.Expressions;
using TaskService.Domain.Entities;

namespace TaskService.Application.Tasks.Sorting;

/// <summary>Strategy pattern: the sort order is chosen at run time from the search request.</summary>
public interface ITaskSortingStrategy
{
    IQueryable<TaskItem> Sort(IQueryable<TaskItem> tasks, bool descending);
}

/// <summary>Works on the query, so the database does the sorting. The id keeps pages stable when values are equal.</summary>
public abstract class TaskSortingStrategy<TKey>(Expression<Func<TaskItem, TKey>> key) : ITaskSortingStrategy
{
    public IQueryable<TaskItem> Sort(IQueryable<TaskItem> tasks, bool descending) =>
        (descending ? tasks.OrderByDescending(key) : tasks.OrderBy(key)).ThenBy(t => t.Id);
}

public class PrioritySortingStrategy() : TaskSortingStrategy<int>(t => (int)t.Priority);
public class DueDateSortingStrategy() : TaskSortingStrategy<DateOnly>(t => t.DueDate);
public class CreatedDateSortingStrategy() : TaskSortingStrategy<DateTime>(t => t.CreatedAt);
public class AlphabeticSortingStrategy() : TaskSortingStrategy<string>(t => t.Title);
public class AssigneeSortingStrategy() : TaskSortingStrategy<int?>(t => t.AssigneeId);

public static class TaskSorting
{
    private static readonly Dictionary<string, ITaskSortingStrategy> Strategies = new()
    {
        ["priority"] = new PrioritySortingStrategy(),
        ["dueDate"] = new DueDateSortingStrategy(),
        ["createdDate"] = new CreatedDateSortingStrategy(),
        ["title"] = new AlphabeticSortingStrategy(),
        ["assignee"] = new AssigneeSortingStrategy()
    };

    public static IEnumerable<string> Names => Strategies.Keys;
    public static bool IsKnown(string name) => Strategies.ContainsKey(name);
    public static ITaskSortingStrategy Get(string name) => Strategies[name];
}
