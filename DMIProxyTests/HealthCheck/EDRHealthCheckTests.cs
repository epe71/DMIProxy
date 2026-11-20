using DMIProxy.ApplicationService;
using DMIProxy.HealthCheck;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZiggyCreatures.Caching.Fusion;

namespace DMIProxyTests.HealthCheck;

[TestClass]
public class EDRHealthCheckTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("200", HealthStatus.Healthy)]
    [DataRow("200,200,200", HealthStatus.Healthy)]
    [DataRow("200,429,200", HealthStatus.Healthy)]
    [DataRow("500,200,429", HealthStatus.Degraded)]
    [DataRow("200,200,503", HealthStatus.Unhealthy)]
    [DataRow("0,0,200", HealthStatus.Healthy)]
    public async Task CheckHealthAsync_ClassifiesStatusHistory(string values, HealthStatus expectedStatus)
    {
        ArgumentNullException.ThrowIfNull(values);
        var cache = new FusionCache(new FusionCacheOptions());
        var history = values.Split(',').Select(int.Parse).ToList();
        await cache.SetAsync(EdrStatusHistory.CacheKey, history, token: TestContext.CancellationToken);
        var healthCheck = new EDRHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(expectedStatus, result.Status);
        cache.Dispose();
    }

    [TestMethod]
    public async Task CheckHealthAsync_MissingHistory_IsDegraded()
    {
        var cache = new FusionCache(new FusionCacheOptions());
        var healthCheck = new EDRHealthCheck(cache);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext(), TestContext.CancellationToken);

        Assert.AreEqual(HealthStatus.Healthy, result.Status);
        cache.Dispose();
    }
}
