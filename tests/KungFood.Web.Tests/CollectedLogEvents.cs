using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace KungFood.Web.Tests;

/// <summary>Keeps the log events written to it, and hands out the first one that names a request path.</summary>
internal sealed class CollectedLogEvents : ILogEventSink
{
    private readonly BlockingCollection<LogEvent> _events = [];

    public void Emit(LogEvent logEvent) => _events.Add(logEvent);

    public LogEvent TakeRequestLine(string path)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        return _events
            .GetConsumingEnumerable(limit.Token)
            .First(e =>
                e.Properties.TryGetValue("RequestPath", out var value)
                && value is ScalarValue { Value: string logged }
                && logged == path
            );
    }
}
