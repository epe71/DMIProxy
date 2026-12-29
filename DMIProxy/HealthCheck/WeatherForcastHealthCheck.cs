using DMIProxy.BusinessEntity;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZiggyCreatures.Caching.Fusion;

namespace DMIProxy.HealthCheck;

public class WeatherForcastHealthCheck(IFusionCache cache) : IHealthCheck
{
    private const string DefaultStationId = "2624652";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cachedValue = await cache.TryGetAsync<TextForecast>($"TextForecast-{DefaultStationId}", token: cancellationToken);
        return !cachedValue.HasValue
            ? await Task.FromResult(HealthCheckResult.Degraded($"No Weather Forcast for station: {DefaultStationId}", null, null))
            : await Task.FromResult(HealthCheckResult.Healthy("All good", null));
    }
}