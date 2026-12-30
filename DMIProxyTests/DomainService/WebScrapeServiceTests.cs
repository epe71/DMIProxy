using DMIProxy.BusinessEntity;
using DMIProxy.DomainService;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;
using static DMIProxyTests.DomainService.HttpClientTestHelper;

namespace DMIProxyTests.DomainService;

[TestClass]
public class WebScrapeServiceTests
{
    [TestMethod]
    public async Task ParsesForecastAndUsesCurrentTime()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Local);
        using var factory = CreateFactory("LongTimeOutClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json(/*lang=json,strict*/ """{"regionalForecast":{"valid":"today","headline":"Clear","weatherForecast":"Sunny"}}""")
        });
        var service = CreateService(factory, now);

        var result = await service.GetWeatherForecast("station-1");

        Assert.AreEqual("today", result.Valid);
        Assert.AreEqual("Clear", result.Headline);
        Assert.AreEqual("Sunny", result.Forecast);
        Assert.AreEqual(now, result.TimeStamp);
        Assert.EndsWith("/station-1", factory.LastRequestUri!.AbsolutePath, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task InvalidResponse_ReturnsEmptyForecast()
    {
        using var factory = CreateFactory("LongTimeOutClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("{}")
        });
        var service = CreateService(factory, DateTime.Now);

        var result = await service.GetWeatherForecast("station-1");

        Assert.AreEqual(default, result.TimeStamp);
        Assert.IsNull(result.Valid);
        Assert.IsNull(result.Headline);
        Assert.IsNull(result.Forecast);
    }

    [TestMethod]
    public async Task NullForecastFields_ReturnEmptyStrings()
    {
        using var factory = CreateFactory("LongTimeOutClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json(/*lang=json,strict*/ """{"regionalForecast":{"valid":null,"headline":null,"weatherForecast":null}}""")
        });
        var service = CreateService(factory, DateTime.Now);

        var result = await service.GetWeatherForecast("station-1");

        Assert.AreEqual(string.Empty, result.Valid);
        Assert.AreEqual(string.Empty, result.Headline);
        Assert.AreEqual(string.Empty, result.Forecast);
    }

    private static WebScrapeService CreateService(IHttpClientFactory factory, DateTime now)
    {
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        _ = dateTimeProvider.SetupGet(provider => provider.Now).Returns(now);
        var configuration = new Mock<IConfiguration>();
        _ = configuration.SetupGet(config => config["Dmi:WebScrapeBaseUrl"])
            .Returns("https://www.dmi.dk/dmidk_byvejrWS/rest/json/id/");
        return new WebScrapeService(factory, Mock.Of<ILogger<WebScrapeService>>(), dateTimeProvider.Object, configuration.Object);
    }
}
