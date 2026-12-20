using DMIProxy.BusinessEntity;
using DMIProxy.Contract;
using DMIProxy.HealthCheck;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZiggyCreatures.Caching.Fusion;

namespace DMIProxyTests.HealthCheck;

[TestClass]
public class OtherHealthCheckTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ClimateDataHealthCheck_MissingData_IsDegraded()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        var healthCheck = new ClimateDataHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(HealthStatus.Degraded, result.Status);
        Assert.AreEqual("No Climate Data: HeatingDegreeDays", result.Description);
    }

    [TestMethod]
    public async Task ClimateDataHealthCheck_CachedData_IsHealthy()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        await cache.SetAsync("HeatingDegreeDays", new HomeAssistantDTO(), token: TestContext.CancellationToken);
        var healthCheck = new ClimateDataHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(HealthStatus.Healthy, result.Status);
        Assert.AreEqual("All good", result.Description);
    }

    [TestMethod]
    public async Task MetObsHealthCheck_MissingStation_IsDegraded()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        var healthCheck = CreateMetObsHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(HealthStatus.Degraded, result.Status);
        Assert.AreEqual("No MetObs data", result.Description);
        Assert.IsEmpty(result.Data!);
    }

    [TestMethod]
    public async Task MetObsHealthCheck_MissingRainData_IsDegradedWithStationId()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        await cache.SetAsync("RainCache:StationId", "station-1", token: TestContext.CancellationToken);
        var healthCheck = CreateMetObsHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(HealthStatus.Degraded, result.Status);
        Assert.AreEqual("station-1", result.Data!["Station id"]);
    }

    [TestMethod]
    [DataRow(25, 700, HealthStatus.Unhealthy, "MetObs data is to old")]
    [DataRow(24, 700, HealthStatus.Degraded, "MetObs data delayed")]
    [DataRow(5, 700, HealthStatus.Degraded, "MetObs data delayed")]
    [DataRow(3, 648, HealthStatus.Healthy, "All good")]
    [DataRow(1, 647, HealthStatus.Unhealthy, "To few MetObs data points")]
    [DataRow(1, 648, HealthStatus.Healthy, "All good")]
    public async Task MetObsHealthCheck_ClassifiesCachedRainData(
        int ageInHours,
        int numberReturned,
        HealthStatus expectedStatus,
        string expectedDescription)
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        const string stationId = "station-1";
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        await cache.SetAsync("RainCache:StationId", stationId, token: TestContext.CancellationToken);
        await cache.SetAsync($"Rain-{stationId}", new RainDTO
        {
            TimeStamp = now.AddHours(-ageInHours),
            NumberReturned = numberReturned
        }, token: TestContext.CancellationToken);
        var healthCheck = new MetObsHealthCheck(cache, new FixedDateTimeProvider(now));

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(expectedStatus, result.Status);
        Assert.AreEqual(expectedDescription, result.Description);
        Assert.AreEqual(stationId, result.Data!["Station id"]);
    }

    [TestMethod]
    public async Task WeatherForecastHealthCheck_MissingForecast_IsDegraded()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        var healthCheck = new WeatherForcastHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(HealthStatus.Degraded, result.Status);
        Assert.AreEqual("No Weather Forcast for station: 2624652", result.Description);
    }

    [TestMethod]
    public async Task WeatherForecastHealthCheck_CachedForecast_IsHealthy()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        await cache.SetAsync("TextForecast-2624652", new TextForecast(), token: TestContext.CancellationToken);
        var healthCheck = new WeatherForcastHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(HealthStatus.Healthy, result.Status);
        Assert.AreEqual("All good", result.Description);
    }

    private static MetObsHealthCheck CreateMetObsHealthCheck(IFusionCache cache)
    {
        return new MetObsHealthCheck(cache, new FixedDateTimeProvider(new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc)));
    }

    private sealed class FixedDateTimeProvider(DateTime utcNow) : IDateTimeProvider
    {
        public DateTime Now => utcNow.ToLocalTime();
        public DateTime UtcNow => utcNow;
    }
}
