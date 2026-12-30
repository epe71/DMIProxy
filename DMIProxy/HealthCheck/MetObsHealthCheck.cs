using DMIProxy.BusinessEntity;
using DMIProxy.Contract;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZiggyCreatures.Caching.Fusion;

namespace DMIProxy.HealthCheck;

public class MetObsHealthCheck(IFusionCache cache, IDateTimeProvider dateTimeProvider) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cachedStationId = await cache.TryGetAsync<string>("RainCache:StationId", token: cancellationToken);
        if (!cachedStationId.HasValue || cachedStationId.Value is null)
        {
            return await Task.FromResult(HealthCheckResult.Degraded("No MetObs data", null, null));
        }
        var stationId = cachedStationId.Value;

        var data = new Dictionary<string, object>()
            {
                { "Station id", stationId }
            };

        var cachedRain = await cache.TryGetAsync<RainDto>($"Rain-{stationId}", token: cancellationToken);
        if (!cachedRain.HasValue || cachedRain.Value is null)
        {
            return await Task.FromResult(HealthCheckResult.Degraded("No MetObs data", null, data));
        }
        var cachedValue = cachedRain.Value;

        data = new Dictionary<string, object>()
            {
                { "When was data last updated (zulu time zone)", cachedValue.TimeStamp },
                { "Number of mesaurement in response", cachedValue.NumberReturned },
                { "Station id", stationId }
            };

        var now = dateTimeProvider.UtcNow;
        return await Task.FromResult((cachedValue.TimeStamp, cachedValue.NumberReturned) switch
        {
            var (timestamp, _) when timestamp < now.AddDays(-1) =>
                HealthCheckResult.Unhealthy("MetObs data is to old", null, data),
            var (timestamp, _) when timestamp < now.AddHours(-3) =>
                HealthCheckResult.Degraded("MetObs data delayed", null, data),
            var (_, numberReturned) when numberReturned < 27 * 24 =>
                HealthCheckResult.Unhealthy("To few MetObs data points", null, data),
            _ => HealthCheckResult.Healthy("All good", data)
        });
    }
}
