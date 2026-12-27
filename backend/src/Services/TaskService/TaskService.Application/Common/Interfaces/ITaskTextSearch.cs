namespace TaskService.Application.Common.Interfaces;

public interface ITaskTextSearch
{
    /// <summary>
    /// Ids of tasks whose title or description matches, allowing for small typos. The caller must still check
    /// access. Empty when Elasticsearch is not available.
    /// </summary>
    Task<IReadOnlyList<int>> FindTaskIdsAsync(string text, CancellationToken ct);
}
