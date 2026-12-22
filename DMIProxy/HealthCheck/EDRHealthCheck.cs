using DMIProxy.ApplicationService;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZiggyCreatures.Caching.Fusion;

namespace DMIProxy.HealthCheck;

public class EDRHealthCheck(IFusionCache cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cachedValue = await cache.TryGetAsync<List<int>>(EdrStatusHistory.CacheKey, token: cancellationToken);
        var history = cachedValue.HasValue ? cachedValue.Value : null;
        var data = new Dictionary<string, object>
        {
            { "EDR status history", history ?? [] }
        };

        // An empty history means no EDR request has completed yet, which is normal during startup.
        if (history is { Count: > 0 })
        {
            var lastStatus = history[^1];
            if (lastStatus != 200 && lastStatus != 429)
            {
                return await Task.FromResult(HealthCheckResult.Unhealthy("EDR returned a failing status", null, data));
            }

            if (lastStatus == 429)
            {
                return await Task.FromResult(HealthCheckResult.Degraded("EDR returned HTTP 429", null, data));
            }
        }

        return await Task.FromResult(HealthCheckResult.Healthy("All good", data));
    }
}
