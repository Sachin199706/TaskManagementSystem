using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using UserService.Application.Common.Exceptions;

namespace UserService.API.Middleware;

/// <summary>Turns exceptions into the { error, errors } body that the Angular app reads.</summary>
public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, errors) = exception switch
        {
            ValidationException e => (400, e.Errors.Select(f => f.ErrorMessage).Distinct().ToArray()),
            AuthenticationFailedException e => (401, [e.Message]),
            NotFoundException e => (404, [e.Message]),
            ConflictException e => (409, [e.Message]),
            BadHttpRequestException e => (e.StatusCode, ["The request is not valid."]),
            _ => (500, new[] { "An unexpected error occurred." })
        };

        if (status == 500) logger.LogError(exception, "Unhandled exception");

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { error = errors.FirstOrDefault(), errors }, ct);
        return true;
    }
}
