using System.Text.Json;
using Deed.Api.Extensions;
using Deed.Domain.Errors;
using Deed.Domain.Results;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Deed.Api.Middlewares;

internal sealed class GlobalExceptionHandler(IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested || exception is TaskCanceledException or OperationCanceledException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var error = ParseException(exception);

        if (error.Type == ErrorType.Failure)
        {
            Log.Error(exception, "Unhandled exception occured");
        }
        else
        {
            Log.Warning(exception, "Request rejected: {Code}", error.Code);
        }

        await ResultExtensions
            .ToProblemDetails([error], ShowsDetail ? Describe(exception) : null)
            .ExecuteAsync(httpContext);

        return true;
    }

    private bool ShowsDetail => !environment.IsProduction();

    private static string Describe(Exception exception)
    {
        var root = exception;

        while (root.InnerException is not null)
        {
            root = root.InnerException;
        }

        return root == exception
            ? $"{exception.GetType().Name}: {exception.Message}"
            : $"{exception.GetType().Name}: {exception.Message} ({root.GetType().Name}: {root.Message})";
    }

    private static Error ParseException(Exception exception)
        => exception switch
        {
            BadHttpRequestException or JsonException => DomainErrors.General.InvalidRequest,
            DbUpdateConcurrencyException => DomainErrors.General.ConcurrencyConflict,
            DbUpdateException dbUpdate when dbUpdate.IsUniqueViolation() => DomainErrors.General.DuplicateEntry,
            _ => DomainErrors.General.Exception
        };
}
