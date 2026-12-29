using DMIProxy.ApplicationService;
using DMIProxy.Contract;
using DMIProxy.DomainService;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Collections.ObjectModel;
using System.Net;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.NullObjects;

namespace DMIProxyTests.ApplicationService;

[TestClass]
public class EdrApplicationServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task GetEdrForecast_CloudParameterRequestsCloudBatch()
    {
        using var forecastCache = new NullFusionCache(new FusionCacheOptions());
        using var statusCache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(statusCache);

        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(service => service.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ReturnsAsync(new EdrForecastResult(HttpStatusCode.OK,
                [new HomeAssistantDTO { Name = "cloud-transmittance", Description = "Cloud", Data = [] }]));
        var service = CreateService(edrService.Object, forecastCache, history);

        var result = await service.GetEdrForecast("cloud-transmittance");

        Assert.AreEqual("cloud-transmittance", result.Name);
        edrService.Verify(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()), Times.Once);
    }

    [TestMethod]
    public async Task GetEdrForecast_ParametersInSameBatchShareCachedUpstreamCall()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(cache);
        var upstreamStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var upstreamResult = new TaskCompletionSource<EdrForecastResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .Returns(() =>
            {
                _ = upstreamStarted.TrySetResult();
                return upstreamResult.Task;
            });
        var service = CreateService(edrService.Object, cache, history);

        var windSpeedTask = service.GetEdrForecast("wind-speed");
        await upstreamStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.CancellationToken);
        var windDirectionTask = service.GetEdrForecast("wind-dir");
        upstreamResult.SetResult(new EdrForecastResult(HttpStatusCode.OK,
            [
                new HomeAssistantDTO { Name = "wind-speed", Description = "Wind speed", Data = [] },
                new HomeAssistantDTO { Name = "wind-dir", Description = "Wind direction", Data = [] }
            ]));
        var results = await Task.WhenAll(windSpeedTask, windDirectionTask);

        Assert.AreEqual("wind-speed", results[0].Name);
        Assert.AreEqual("wind-dir", results[1].Name);
        edrService.Verify(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()), Times.Once);
    }

    [TestMethod]
    public async Task GetEdrForecast_UnknownParameterRequestsOnlyThatParameter()
    {
        using var forecastCache = new NullFusionCache(new FusionCacheOptions());
        using var statusCache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(statusCache);
        var expectedParameters = new Collection<string> { "custom-parameter" };
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ReturnsAsync(new EdrForecastResult(HttpStatusCode.OK,
                [new HomeAssistantDTO { Name = "custom-parameter", Description = "Custom", Data = [] }]));
        var service = CreateService(edrService.Object, forecastCache, history);

        _ = await service.GetEdrForecast("custom-parameter");

        edrService.Verify(upstream => upstream.GetEdrForecast(It.Is<Collection<string>>(
            parameters => parameters.SequenceEqual(expectedParameters))), Times.Once);
    }

    [TestMethod]
    public async Task GetEdrForecast_EmptyForecastCollection_ThrowsDescriptiveException()
    {
        using var forecastCache = new NullFusionCache(new FusionCacheOptions());
        using var statusCache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(statusCache);
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ReturnsAsync(new EdrForecastResult(HttpStatusCode.OK, []));
        var service = CreateService(edrService.Object, forecastCache, history);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.GetEdrForecast("wind-speed"));

        Assert.AreEqual("Failed to retrieve forecast data: wind-speed", exception.Message);
        var statuses = await statusCache.TryGetAsync<List<int>>(EdrStatusHistory.CacheKey, token: TestContext.CancellationToken);
        Assert.AreSequenceEqual([(int)HttpStatusCode.OK], statuses.Value);
    }

    [TestMethod]
    public async Task GetEdrForecast_NullForecastCollection_ThrowsDescriptiveException()
    {
        using var forecastCache = new NullFusionCache(new FusionCacheOptions());
        using var statusCache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(statusCache);
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ReturnsAsync(new EdrForecastResult(HttpStatusCode.OK, null!));
        var service = CreateService(edrService.Object, forecastCache, history);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.GetEdrForecast("wind-speed"));

        Assert.AreEqual("Failed to retrieve forecast data: wind-speed", exception.Message);
    }

    [TestMethod]
    public async Task GetEdrForecast_NoMatchingDto_ThrowsAndStillCachesReturnedDtos()
    {
        using var forecastCache = new NullFusionCache(new FusionCacheOptions());
        using var statusCache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(statusCache);
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ReturnsAsync(new EdrForecastResult(HttpStatusCode.OK,
                [new HomeAssistantDTO { Name = "relative-humidity-2m", Description = "Humidity", Data = [] }]));
        var service = CreateService(edrService.Object, forecastCache, history);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.GetEdrForecast("wind-speed"));

        Assert.AreEqual("Forecast data not saved in cache after update", exception.Message);
    }

    [TestMethod]
    public async Task GetEdrForecast_GenericUpstreamFailure_RecordsUnknownStatus()
    {
        using var forecastCache = new NullFusionCache(new FusionCacheOptions());
        using var statusCache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(statusCache);
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ThrowsAsync(new InvalidOperationException("unexpected failure"));
        var logger = new Mock<ILogger<EdrApplicationService>>();
        var service = new EdrApplicationService(edrService.Object, forecastCache, history, logger.Object);

        _ = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.GetEdrForecast("wind-speed"));

        var statuses = await statusCache.TryGetAsync<List<int>>(EdrStatusHistory.CacheKey, token: TestContext.CancellationToken);
        Assert.AreSequenceEqual([0], statuses.Value);
        logger.Verify(log => log.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state != null && (state.ToString() ?? string.Empty).Contains("An error occurred while retrieving EDR forecast data", StringComparison.Ordinal)),
            It.IsAny<InvalidOperationException>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [TestMethod]
    public async Task GetEdrForecast_FailureReturnsFallbackDTOFromCache()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(cache);
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ThrowsAsync(new HttpRequestException("upstream offline"));
        var service = CreateService(edrService.Object, cache, history);

        var result = await service.GetEdrForecast("wind-speed");

        Assert.AreEqual("wind-speed", result.Name);
        Assert.AreEqual("No data ready right now", result.Description);
    }

    [TestMethod]
    public async Task GetEdrForecast_CachesDistinctRequestedParameters()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        using var history = new EdrStatusHistory(cache);
        var edrService = new Mock<IEdrService>();
        _ = edrService
            .Setup(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()))
            .ReturnsAsync((Collection<string> parameters) => new EdrForecastResult(HttpStatusCode.OK,
                [with([.. parameters.Select(parameter => new HomeAssistantDTO
                {
                    Name = parameter,
                    Description = parameter,
                    Data = []
                })])]));
        var service = CreateService(edrService.Object, cache, history);

        var first = await service.GetEdrForecast("wind-speed");
        var second = await service.GetEdrForecast("cloud-transmittance");

        Assert.AreEqual("wind-speed", first.Name);
        Assert.AreEqual("cloud-transmittance", second.Name);
        edrService.Verify(upstream => upstream.GetEdrForecast(It.IsAny<Collection<string>>()), Times.Exactly(2));
    }

    private static EdrApplicationService CreateService(IEdrService edrService, IFusionCache cache, EdrStatusHistory history) => new(edrService, cache, history, NullLogger<EdrApplicationService>.Instance);
}
