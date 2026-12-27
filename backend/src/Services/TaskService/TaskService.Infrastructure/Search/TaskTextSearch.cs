using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.Logging;
using TaskService.Application.Common.Interfaces;

namespace TaskService.Infrastructure.Search;

/// <summary>What Elasticsearch knows about a task. The database stays the source for everything shown.</summary>
public record TaskDocument(int Id, string Title, string Description)
{
    public const string Index = "tasks";
}

public class TaskTextSearch(ElasticsearchClient elastic, ILogger<TaskTextSearch> logger) : ITaskTextSearch
{
    // The most that Elasticsearch returns for one search by default
    private const int MaxResults = 10_000;
    private static readonly Fields Fields = new[] { "title", "description" }!;

    public async Task<IReadOnlyList<int>> FindTaskIdsAsync(string text, CancellationToken ct)
    {
        var response = await elastic.SearchAsync<TaskDocument>(new SearchRequest(TaskDocument.Index)
        {
            Size = MaxResults,
            SourceIncludes = new[] { "id" },
            Query = new BoolQuery
            {
                Should =
                [
                    // The last word may be unfinished, because the page searches while you type
                    new MultiMatchQuery
                    {
                        Query = text, Fields = Fields, Type = TextQueryType.BoolPrefix, Operator = Operator.And
                    },
                    new MultiMatchQuery
                    {
                        Query = text, Fields = Fields, Fuzziness = new Fuzziness("AUTO"), Operator = Operator.And
                    }
                ]
            }
        }, ct);
        if (response.IsValidResponse) return response.Documents.Select(d => d.Id).ToList();

        ct.ThrowIfCancellationRequested();
        logger.LogWarning("Elasticsearch did not answer, so only titles were searched");
        return [];
    }
}
