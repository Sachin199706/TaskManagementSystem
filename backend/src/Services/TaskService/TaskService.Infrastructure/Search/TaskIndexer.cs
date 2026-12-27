using Elastic.Clients.Elasticsearch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TaskService.Domain.Enums;
using TaskService.Infrastructure.Data;

namespace TaskService.Infrastructure.Search;

/// <summary>
/// Copies changed tasks to Elasticsearch every few seconds. It copies all tasks at startup and after a failure,
/// so an outage, or an index that was lost, repairs itself.
/// </summary>
public class TaskIndexer(ElasticsearchClient elastic, IServiceScopeFactory scopes, ILogger<TaskIndexer> logger)
    : BackgroundService
{
    private const int BatchSize = 500;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(15);

    // A change gets its time before it is saved, so look back a little to not miss a slow save
    private static readonly TimeSpan Overlap = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var since = DateTime.MinValue;
        var failing = false;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var started = DateTime.UtcNow;
                await CopyChangesAsync(since, ct);
                since = started - Overlap;
                if (failing) logger.LogInformation("Elasticsearch is available again");
                failing = false;
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                if (!failing) logger.LogWarning("Tasks could not be copied to Elasticsearch: {Reason}", e.Message);
                failing = true;
                since = DateTime.MinValue;
            }
            await Task.Delay(failing ? PauseAfterFailure : Pause, ct).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task CopyChangesAsync(DateTime since, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaskDbContext>();

        for (var lastId = 0;;)
        {
            var batch = await db.Tasks.Where(t => t.UpdatedAt >= since && t.Id > lastId).OrderBy(t => t.Id)
                .Take(BatchSize).Select(t => new TaskDocument(t.Id, t.Title, t.Description)).ToListAsync(ct);
            if (batch.Count == 0) break;
            Check(await elastic.BulkAsync(b => b.Index(TaskDocument.Index).IndexMany(batch, (op, t) => op.Id(t.Id)), ct));
            lastId = batch[^1].Id;
        }

        for (var lastId = 0;;)
        {
            var batch = await db.ChangeLogs
                .Where(l => l.ChangeType == ChangeType.Deleted && l.Timestamp >= since && l.Id > lastId)
                .OrderBy(l => l.Id).Take(BatchSize).Select(l => new { l.Id, l.TaskId }).ToListAsync(ct);
            if (batch.Count == 0) break;
            // Deleting a document that is not there is reported per item and is fine
            var response = await elastic.BulkAsync(b => b.Index(TaskDocument.Index)
                .DeleteMany(batch.Select(l => new TaskDocument(l.TaskId, "", ""))), ct);
            if (!response.ApiCallDetails.HasSuccessfulStatusCode) Check(response);
            lastId = batch[^1].Id;
        }
    }

    private static void Check(BulkResponse response)
    {
        if (!response.IsValidResponse)
            throw new InvalidOperationException(response.ElasticsearchServerError?.Error?.Reason
                ?? response.ApiCallDetails.OriginalException?.Message ?? "Elasticsearch refused the tasks.");
    }
}
