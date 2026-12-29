using Microsoft.Extensions.Logging;

namespace Deed.Tests.Integration.Infrastructure;

internal sealed class CapturingLoggerProvider(List<(LogLevel Level, string Message)> logs) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, logs);

    public void Dispose()
    {
    }
}
