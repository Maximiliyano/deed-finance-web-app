using Deed.Api.Extensions;
using Deed.Domain.Errors;
using Deed.Domain.Results;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Deed.Api.Middlewares;

internal sealed class GlobalExceptionHandler : IExceptionHandler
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

        Log.Error(exception, "Unhandled exception occured");

        await ResultExtensions
            .ToProblemDetails([ParseException(exception)])
            .ExecuteAsync(httpContext);

        return true;
    }

    private static Error ParseException(Exception exception)
        => exception switch
        {
            DbUpdateConcurrencyException => DomainErrors.General.ConcurrencyConflict,
            DbUpdateException dbUpdate when dbUpdate.IsUniqueViolation() => DomainErrors.General.DuplicateEntry,
            _ => DomainErrors.General.Exception
        };
}
