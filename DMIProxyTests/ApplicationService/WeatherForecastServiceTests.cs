using DMIProxy.ApplicationService;
using DMIProxy.BusinessEntity;
using DMIProxy.DomainService;
using Moq;
using System.Collections.ObjectModel;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.NullObjects;

namespace DMIProxyTests.ApplicationService;

[TestClass]
public class WeatherForecastServiceTests
{
    [TestMethod]
    public async Task GetWeatherForecast_ShouldReturnTrimmedForecast()
    {
        // Arrange
        var stationId = "12345";
        var forecast = new TextForecast
        {
            TimeStamp = DateTime.Now,
            Headline = "Test Forecast",
            Forecast = "Temp. 20°C. I aften bliver det klart."
        };
        var webScrapeServiceMock = new Mock<IWebScrapeService>();
        _ = webScrapeServiceMock.Setup(s => s.GetWeatherForecast(stationId)).ReturnsAsync(forecast);

        var timeSpanCalculatorMock = new Mock<ITimeSpanCalculator>();
        _ = timeSpanCalculatorMock.Setup(t => t.FixTime(It.Is<Collection<TimeOnly>>(times =>
            times.SequenceEqual(new[] { new TimeOnly(6, 0), new TimeOnly(10, 0), new TimeOnly(18, 0) }))))
            .Returns(TimeSpan.FromHours(1));

        var nullCache = new NullFusionCache(new FusionCacheOptions());

        var service = new WeatherForecastService(webScrapeServiceMock.Object, timeSpanCalculatorMock.Object, nullCache);

        // Act
        var result = await service.GetWeatherForecast(stationId);

        // Assert
        Assert.AreEqual(forecast.TimeStamp, result.Time);
        Assert.AreEqual(forecast.Headline, result.Headline);
        Assert.AreEqual("Temperatur 20°C.", result.Message);
        timeSpanCalculatorMock.Verify(t => t.FixTime(It.Is<Collection<TimeOnly>>(times =>
            times.SequenceEqual(new[] { new TimeOnly(6, 0), new TimeOnly(10, 0), new TimeOnly(18, 0) }))), Times.Once);
        nullCache.Dispose();
    }

    [TestMethod]
    public async Task GetWeatherForecast_UsesSeparateCacheEntriesForEachStation()
    {
        using var cache = new FusionCache(new FusionCacheOptions());
        var webScrapeServiceMock = new Mock<IWebScrapeService>();
        _ = webScrapeServiceMock
            .Setup(service => service.GetWeatherForecast(It.IsAny<string>()))
            .ReturnsAsync((string stationId) => new TextForecast
            {
                TimeStamp = new DateTime(2026, 12, 20, 12, 0, 0),
                Headline = $"Forecast for {stationId}",
                Forecast = $"Weather for {stationId}"
            });
        var timeSpanCalculatorMock = new Mock<ITimeSpanCalculator>();
        _ = timeSpanCalculatorMock
            .Setup(calculator => calculator.FixTime(It.IsAny<Collection<TimeOnly>>()))
            .Returns(TimeSpan.FromHours(1));
        var service = new WeatherForecastService(webScrapeServiceMock.Object, timeSpanCalculatorMock.Object, cache);

        var first = await service.GetWeatherForecast("station-1");
        var second = await service.GetWeatherForecast("station-2");

        Assert.AreEqual("Forecast for station-1", first.Headline);
        Assert.AreEqual("Forecast for station-2", second.Headline);
        webScrapeServiceMock.Verify(scraper => scraper.GetWeatherForecast("station-1"), Times.Once);
        webScrapeServiceMock.Verify(scraper => scraper.GetWeatherForecast("station-2"), Times.Once);
    }
}
