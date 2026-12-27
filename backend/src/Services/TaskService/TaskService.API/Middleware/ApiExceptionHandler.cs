using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using TaskService.Application.Common.Exceptions;
using TaskService.Domain.States;

namespace TaskService.API.Middleware;

/// <summary>Turns exceptions into the { error, errors } body that the Angular app reads.</summary>
public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, errors) = exception switch
        {
            ValidationException e => (400, e.Errors.Select(f => f.ErrorMessage).Distinct().ToArray()),
            ServiceUnavailableException e => (503, [e.Message]),
            NotFoundException e => (404, [e.Message]),
            ConflictException e => (409, [e.Message]),
            InvalidStateTransitionException e => (409, [e.Message]),
            BadHttpRequestException e => (e.StatusCode, ["The request is not valid."]),
            _ => (500, new[] { "An unexpected error occurred." })
        };

        if (status is 500 or 503) logger.LogError(exception, "Request failed with status {Status}", status);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { error = errors.FirstOrDefault(), errors }, ct);
        return true;
    }
}
