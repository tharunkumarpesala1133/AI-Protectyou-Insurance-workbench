using ClaimsWorkbench.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsWorkbench.Api.Services;

/// <summary>Maps domain exceptions to RFC 7807 problem responses so the UI gets one consistent error shape.</summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        var (status, title) = ex switch
        {
            NotFoundException => (404, "Not found"),
            ConflictException => (409, "Stale data"),
            RuleViolationException => (422, "Business rule violated"),
            BadHttpRequestException => (400, "Bad request"),
            _ => (500, "Unexpected error"),
        };
        if (status == 500) log.LogError(ex, "Unhandled exception");

        var problem = new ProblemDetails
        {
            Status = status, Title = title,
            Detail = status == 500 ? "Something went wrong. Please try again." : ex.Message,
            Instance = ctx.Request.Path,
        };
        if (ex is ConflictException c) problem.Extensions["currentVersion"] = c.CurrentVersion;
        problem.Extensions["traceId"] = ctx.TraceIdentifier;

        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
