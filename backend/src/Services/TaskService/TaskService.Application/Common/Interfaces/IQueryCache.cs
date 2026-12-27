namespace TaskService.Application.Common.Interfaces;

/// <summary>Keeps query results in Redis. Without Redis everything still works, straight from the database.</summary>
public interface IQueryCache
{
    Task<T> GetOrAddAsync<T>(string key, Func<Task<T>> load, CancellationToken ct);

    /// <summary>Drops all results. One task shows up in many searches and in its parent, so all go at once.</summary>
    Task ClearAsync();
}
