using Deed.Api.Middlewares;
using Microsoft.Extensions.Logging;

namespace Deed.Tests.Integration.Infrastructure;

internal sealed class CapturingLogger(
    string category,
    List<(LogLevel Level, string Message)> logs) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (category.Contains(nameof(SessionRejectionMiddleware), StringComparison.Ordinal))
        {
            logs.Add((logLevel, formatter(state, exception)));
        }
    }
}
