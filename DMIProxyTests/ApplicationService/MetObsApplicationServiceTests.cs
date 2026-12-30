using DMIProxy.BusinessEntity.MetObs;
using DMIProxy.Contract;
using DMIProxy.DomainService;
using Moq;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.NullObjects;
using DMIProxy.ApplicationService;

namespace DMIProxyTests.ApplicationService;

[TestClass]
public class MetObsApplicationServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task GetRain_ShouldReturnRainDTO()
    {
        // Arrange
        var stationId = "12345";
        var metObsData = new DmiMetObsData
        {
            TimeStamp = DateTime.Now,
            Features =
            [
                new()
                {
                    Properties = new Properties
                    {
                        ParameterId = "precip_past1h",
                        Observed = DateTime.Now,
                        Value = 2
                    }
                }
            ],
            NumberReturned = 1
        };

        var expectedRainDto = new RainDto()
        {
            Rain1h = metObsData.Rain1h(),
            RainToday = metObsData.RainToday(),
            RainThisMonth = metObsData.RainThisMonth(),
            TimeStamp = metObsData.TimeStamp,
            NumberReturned = metObsData.NumberReturned
        };

        var metObsServiceMock = new Mock<IMetObsService>();
        _ = metObsServiceMock.Setup(s => s.GetRain(stationId)).ReturnsAsync(metObsData);

        var timeSpanCalculatorMock = new Mock<ITimeSpanCalculator>();
        _ = timeSpanCalculatorMock.Setup(t => t.AtTheTopOfTheHour(3)).Returns(TimeSpan.FromHours(3));

        var nullCache = new NullFusionCache(new FusionCacheOptions());
        var service = new MetObsApplicationService(metObsServiceMock.Object, timeSpanCalculatorMock.Object, nullCache);

        // Act
        var result = await service.GetRain(stationId);

        // Assert
        Assert.AreEqual(expectedRainDto.Rain1h, result.Rain1h);
        Assert.AreEqual(expectedRainDto.RainToday, result.RainToday);
        Assert.AreEqual(expectedRainDto.RainThisMonth, result.RainThisMonth);
        Assert.AreEqual(expectedRainDto.TimeStamp, result.TimeStamp);
        Assert.AreEqual(expectedRainDto.NumberReturned, result.NumberReturned);
        nullCache.Dispose();
    }

    [TestMethod]
    public async Task GetRain_GetNoData_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var stationId = "12345";

        var metObsServiceMock = new Mock<IMetObsService>();
        var timeSpanCalculatorMock = new Mock<ITimeSpanCalculator>();
        _ = timeSpanCalculatorMock.Setup(t => t.AtTheTopOfTheHour(3)).Returns(TimeSpan.FromHours(3));

        var nullCache = new NullFusionCache(new FusionCacheOptions());
        var service = new MetObsApplicationService(metObsServiceMock.Object, timeSpanCalculatorMock.Object, nullCache);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await service.GetRain(stationId)
        );
        Assert.AreEqual("Failed to retrieve rain data.", exception.Message);
        nullCache.Dispose();
    }

    [TestMethod]
    public async Task GetRain_CachesPerStationAndRecordsLastStationId()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        var metObsServiceMock = new Mock<IMetObsService>();
        _ = metObsServiceMock
            .Setup(service => service.GetRain(It.IsAny<string>()))
            .ReturnsAsync((string id) => new DmiMetObsData
            {
                Features = [],
                TimeStamp = new DateTime(2026, 12, 20, 12, 0, 0),
                NumberReturned = id == "station-1" ? 1 : 2
            });
        var timeSpanCalculatorMock = new Mock<ITimeSpanCalculator>();
        _ = timeSpanCalculatorMock
            .Setup(calculator => calculator.AtTheTopOfTheHour(3))
            .Returns(TimeSpan.FromHours(3));
        var service = new MetObsApplicationService(metObsServiceMock.Object, timeSpanCalculatorMock.Object, cache);

        var firstStationFirstCall = await service.GetRain("station-1");
        var firstStationSecondCall = await service.GetRain("station-1");
        var secondStationCall = await service.GetRain("station-2");
        var cachedStationId = await cache.TryGetAsync<string>("RainCache:StationId", token: TestContext.CancellationToken);

        Assert.AreEqual(1, firstStationFirstCall.NumberReturned);
        Assert.AreEqual(1, firstStationSecondCall.NumberReturned);
        Assert.AreEqual(2, secondStationCall.NumberReturned);
        Assert.IsTrue(cachedStationId.HasValue);
        Assert.AreEqual("station-2", cachedStationId.Value);
        metObsServiceMock.Verify(scraper => scraper.GetRain("station-1"), Times.Once);
        metObsServiceMock.Verify(scraper => scraper.GetRain("station-2"), Times.Once);
        timeSpanCalculatorMock.Verify(calculator => calculator.AtTheTopOfTheHour(3), Times.Exactly(3));
    }

    [TestMethod]
    public async Task GetRain_WhenCacheReturnsNull_ThrowsInvalidOperationException()
    {
        var cacheMock = new Mock<IFusionCache>();
        _ = cacheMock
            .SetupGet(cache => cache.DefaultEntryOptions)
            .Returns(new FusionCacheEntryOptions());
        _ = cacheMock
            .Setup(cache => cache.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<FusionCacheFactoryExecutionContext<RainDto>, CancellationToken, Task<RainDto>>>(),
                It.IsAny<MaybeValue<RainDto>>(),
                It.IsAny<FusionCacheEntryOptions>(),
                It.IsAny<IEnumerable<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RainDto)null!);

        var timeSpanCalculatorMock = new Mock<ITimeSpanCalculator>();
        _ = timeSpanCalculatorMock
            .Setup(calculator => calculator.AtTheTopOfTheHour(3))
            .Returns(TimeSpan.FromHours(3));
        var service = new MetObsApplicationService(
            Mock.Of<IMetObsService>(), timeSpanCalculatorMock.Object, cacheMock.Object);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.GetRain("station-1"));

        Assert.AreEqual("Rain data could not be retrieved.", exception.Message);
    }
}
