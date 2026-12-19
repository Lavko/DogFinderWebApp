using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace DogFinderApi.Tests;

internal sealed class CapturedLogs : ILoggerProvider
{
    internal ConcurrentQueue<string> Messages { get; } = new();

    public ILogger CreateLogger(string categoryName) => new CapturedLogger(Messages);
    public void Dispose() { }
}
