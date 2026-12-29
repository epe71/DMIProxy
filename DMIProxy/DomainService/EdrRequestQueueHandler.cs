using System.Diagnostics;

namespace DMIProxy.DomainService;

public sealed class EdrRequestPacer(TimeSpan minimumInterval) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly long _minimumIntervalTicks = ToStopwatchTicks(minimumInterval);
    private long _nextRequestTimestamp;

    public async Task WaitTurnAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = Stopwatch.GetTimestamp();
            var ticksToWait = _nextRequestTimestamp - now;
            if (ticksToWait > 0)
            {
                var delay = TimeSpan.FromSeconds((double)ticksToWait / Stopwatch.Frequency);
                await Task.Delay(delay, cancellationToken);
            }

            _nextRequestTimestamp = Stopwatch.GetTimestamp() + _minimumIntervalTicks;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    public void Dispose()
    {
        _gate.Dispose();
    }

    private static long ToStopwatchTicks(TimeSpan interval)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, TimeSpan.Zero);
        return (long)(interval.TotalSeconds * Stopwatch.Frequency);
    }
}

public sealed class EdrRequestQueueHandler(EdrRequestPacer requestPacer) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await requestPacer.WaitTurnAsync(cancellationToken);
        return await base.SendAsync(request, cancellationToken);
    }
}
