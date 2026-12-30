using DMIProxy.Contract;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZiggyCreatures.Caching.Fusion;

namespace DMIProxy.HealthCheck;

public class ClimateDataHealthCheck(IFusionCache cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cachedValue = await cache.TryGetAsync<HomeAssistantDto>("HeatingDegreeDays", token: cancellationToken);
        return !cachedValue.HasValue
            ? await Task.FromResult(HealthCheckResult.Degraded("No Climate Data: HeatingDegreeDays", null, null))
            : await Task.FromResult(HealthCheckResult.Healthy("All good", null));
    }
}
