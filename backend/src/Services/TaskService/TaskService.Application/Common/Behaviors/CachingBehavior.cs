using System.Text.Json;
using MediatR;
using TaskService.Application.Common.Interfaces;

namespace TaskService.Application.Common.Behaviors;

/// <summary>Marks a query whose result may come from the cache.</summary>
public interface ICachedQuery
{
    bool UseCache { get; }
}

public class CachingBehavior<TRequest, TResponse>(IQueryCache cache, ICurrentUser user)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : ICachedQuery
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (!request.UseCache) return next();
        // What a query returns depends on who asks
        var key = $"{typeof(TRequest).Name}:{user.Id}:{user.IsAdmin}:{JsonSerializer.Serialize(request)}";
        return cache.GetOrAddAsync(key, () => next(), ct);
    }
}
