using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using TaskService.Application.Common.Interfaces;

namespace TaskService.Infrastructure.Caching;

/// <summary>
/// Every key holds a version, and clearing the cache means changing the version. A result that was read
/// from the database before a change is stored under the old version, so nobody gets it afterwards.
/// </summary>
public class RedisQueryCache(IDistributedCache cache, ILogger<RedisQueryCache> logger) : IQueryCache
{
    private const string VersionKey = "version";

    // Also the longest time that old data can show if Redis fails exactly when the cache should be cleared
    private static readonly DistributedCacheEntryOptions Entry =
        new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1) };

    public async Task<T> GetOrAddAsync<T>(string key, Func<Task<T>> load, CancellationToken ct)
    {
        string? versionedKey = null;
        try
        {
            versionedKey = $"{await cache.GetStringAsync(VersionKey, ct) ?? await StartNewVersionAsync()}:{key}";
            if (await cache.GetStringAsync(versionedKey, ct) is { } json) return JsonSerializer.Deserialize<T>(json)!;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            LogUnavailable(e);
            return await load();
        }

        var result = await load();
        try
        {
            await cache.SetStringAsync(versionedKey, JsonSerializer.Serialize(result), Entry, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            LogUnavailable(e);
        }
        return result;
    }

    public async Task ClearAsync()
    {
        try
        {
            await StartNewVersionAsync();
        }
        catch (Exception e)
        {
            LogUnavailable(e);
        }
    }

    private async Task<string> StartNewVersionAsync()
    {
        var version = Guid.NewGuid().ToString("N");
        await cache.SetStringAsync(VersionKey, version);
        return version;
    }

    private void LogUnavailable(Exception e) => logger.LogDebug(e, "Redis is not available, so the cache is skipped");
}
