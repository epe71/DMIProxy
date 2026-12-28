using DMIProxy.BusinessEntity;
using DMIProxy.DomainService;
using Microsoft.Extensions.Logging;
using Moq;
using System.Collections.ObjectModel;
using System.Net;
using System.Text;

namespace DMIProxyTests.DomainService;

[TestClass]
public class HttpDomainServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ClimateDataService_DeserializesResponseAndBuildsQuery()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("""{"type":"FeatureCollection","features":[],"numberReturned":0,"timeStamp":"2025-01-01T00:00:00Z","links":[]}""")
        });
        var service = CreateClimateDataService(factory);

        var result = await service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100);

        Assert.IsEmpty(result.Features);
        Assert.IsNotNull(factory.LastRequestUri);
        Assert.AreEqual("?parameterId=mean_temp&limit=100&qcStatus=manual&timeResolution=day", factory.LastRequestUri.Query);
    }

    [TestMethod]
    public async Task ClimateDataService_NullPayload_ThrowsInvalidDataException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("null")
        });
        var service = CreateClimateDataService(factory);

        var exception = await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
            service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100));
        Assert.AreEqual("No response from DMI-ClimateData", exception.Message);
    }

    [TestMethod]
    public async Task ClimateDataService_DeserializesPropertyNamesWithoutCaseSensitivity()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("""{"Type":"FeatureCollection","Features":[],"NumberReturned":3,"TimeStamp":"2025-01-01T00:00:00Z","Links":[]}""")
        });
        var service = CreateClimateDataService(factory);

        var result = await service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100);

        Assert.AreEqual("FeatureCollection", result.Type);
        Assert.AreEqual(3, result.NumberReturned);
    }

    [TestMethod]
    public async Task ClimateDataService_NonSuccessResponse_ThrowsHttpRequestException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var service = CreateClimateDataService(factory);

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
    }

    [TestMethod]
    public void ClimateDataService_NullHttpClientFactory_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
            new ClimateDataService(null!, Mock.Of<ILogger<MetObsService>>()));
    }

    [TestMethod]
    public void ClimateDataService_NullLogger_ThrowsArgumentNullException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK));

        Assert.ThrowsExactly<ArgumentNullException>(() => new ClimateDataService(factory, null!));
    }

    [TestMethod]
    public async Task MetObsService_DeserializesResponseAndEscapesStationId()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("""{"type":"FeatureCollection","features":[],"numberReturned":0,"timeStamp":"2025-01-01T00:00:00Z","links":[]}""")
        });
        var service = CreateMetObsService(factory);

        var result = await service.GetRain("station 1&2");

        Assert.IsEmpty(result.Features);
        StringAssert.Contains(factory.LastRequestUri!.Query, "stationId=station%201%262", StringComparison.Ordinal);
        StringAssert.Contains(factory.LastRequestUri.Query, "period=latest-month", StringComparison.Ordinal);
        StringAssert.Contains(factory.LastRequestUri.Query, "parameterId=precip_past1h", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task MetObsService_NullPayload_ThrowsInvalidDataException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("null")
        });
        var service = CreateMetObsService(factory);

        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => service.GetRain("station-1"));
    }

    [TestMethod]
    public async Task MetObsService_DeserializesPropertyNamesWithoutCaseSensitivity()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("""{"Type":"FeatureCollection","Features":[],"NumberReturned":3,"TimeStamp":"2025-01-01T00:00:00Z","Links":[]}""")
        });
        var service = CreateMetObsService(factory);

        var result = await service.GetRain("station-1");

        Assert.AreEqual("FeatureCollection", result.Type);
        Assert.AreEqual(3, result.NumberReturned);
    }

    [TestMethod]
    public async Task MetObsService_NonSuccessResponse_ThrowsHttpRequestException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var service = CreateMetObsService(factory);

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.GetRain("station-1"));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
    }

    [TestMethod]
    public void MetObsService_NullHttpClientFactory_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new MetObsService(null!, Mock.Of<ILogger<MetObsService>>()));
    }

    [TestMethod]
    public void MetObsService_NullLogger_ThrowsArgumentNullException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK));

        Assert.ThrowsExactly<ArgumentNullException>(() => new MetObsService(factory, null!));
    }

    [TestMethod]
    public async Task EdrService_ConvertsForecastParameters()
    {
        var cases = new (string Parameter, double[] Values, double[] Expected)[]
        {
            ("temperature-2m", [273.15, 274.25], [0, 1.1]),
            ("relative-humidity-2m", [0.1234], [0.12]),
            ("wind-speed", [1.26], [1.3]),
            ("gust-wind-speed-10m", [1.26], [1.3]),
            ("pressure-sealevel", [101325], [1013.2]),
            ("wind-dir", [274.6], [275]),
            ("fraction-of-cloud-cover", [0.1234], [12.34]),
            ("cloud-transmittance", [0.1234], [12.34]),
            ("total-precipitation", [0.2, 0.7], [0, 0.5]),
            ("global-radiation-flux", [100, 1200], [0, 1.1]),
            ("visibility", [1000.8, 12000.0], [1001, 12000]),
            ("unknown-parameter", [4.25], [4.25])
        };

        foreach (var testCase in cases)
        {
            using var factory = CreateFactory("EdrClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Json(CreateForecastJson(testCase.Parameter, testCase.Values))
            });
            var service = CreateEdrService(factory);

            var result = await service.GetEdrForecast(new Collection<string> { testCase.Parameter });

            Assert.AreEqual(HttpStatusCode.OK, result.StatusCode);
            Assert.AreEqual(testCase.Parameter, result.Forecasts[0].Name);
            Assert.AreEqual(testCase.Parameter, result.Forecasts[0].Description);
            Assert.HasCount(testCase.Expected.Length, result.Forecasts[0].Data);
            for (var index = 0; index < testCase.Expected.Length; index++)
            {
                Assert.AreEqual(testCase.Expected[index], result.Forecasts[0].Data[index].Value, 0.0001);
            }
        }
    }

    [TestMethod]
    public async Task EdrService_429Response_ThrowsRateLimitExceptionWithRetryAfter()
    {
        using var factory = CreateFactory("EdrClient", _ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(15));
            return response;
        });
        var service = CreateEdrService(factory);

        var exception = await Assert.ThrowsExactlyAsync<DmiUpstreamRateLimitException>(() =>
            service.GetEdrForecast(new Collection<string> { "temperature-2m" }));

        Assert.AreEqual(TimeSpan.FromSeconds(15), exception.RetryAfter);
    }

    [TestMethod]
    public async Task WebScrapeService_ParsesForecastAndUsesCurrentTime()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Local);
        using var factory = CreateFactory("LongTimeOutClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("""{"regionalForecast":{"valid":"today","headline":"Clear","weatherForecast":"Sunny"}}""")
        });
        var service = CreateWebScrapeService(factory, now);

        var result = await service.GetWeatherForecast("station-1");

        Assert.AreEqual("today", result.Valid);
        Assert.AreEqual("Clear", result.Headline);
        Assert.AreEqual("Sunny", result.Forecast);
        Assert.AreEqual(now, result.TimeStamp);
        StringAssert.EndsWith(factory.LastRequestUri!.AbsolutePath, "/station-1", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task WebScrapeService_InvalidResponse_ReturnsEmptyForecast()
    {
        using var factory = CreateFactory("LongTimeOutClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("{}")
        });
        var service = CreateWebScrapeService(factory, DateTime.Now);

        var result = await service.GetWeatherForecast("station-1");

        Assert.AreEqual(default, result.TimeStamp);
        Assert.IsNull(result.Valid);
        Assert.IsNull(result.Headline);
        Assert.IsNull(result.Forecast);
    }

    [TestMethod]
    public async Task WebScrapeService_NullForecastFields_ReturnEmptyStrings()
    {
        using var factory = CreateFactory("LongTimeOutClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("""{"regionalForecast":{"valid":null,"headline":null,"weatherForecast":null}}""")
        });
        var service = CreateWebScrapeService(factory, DateTime.Now);

        var result = await service.GetWeatherForecast("station-1");

        Assert.AreEqual(string.Empty, result.Valid);
        Assert.AreEqual(string.Empty, result.Headline);
        Assert.AreEqual(string.Empty, result.Forecast);
    }

    private static ClimateDataService CreateClimateDataService(IHttpClientFactory factory)
    {
        return new ClimateDataService(factory, Mock.Of<ILogger<MetObsService>>());
    }

    private static MetObsService CreateMetObsService(IHttpClientFactory factory)
    {
        return new MetObsService(factory, Mock.Of<ILogger<MetObsService>>());
    }

    private static EdrService CreateEdrService(IHttpClientFactory factory)
    {
        return new EdrService(factory);
    }

    private static WebScrapeService CreateWebScrapeService(IHttpClientFactory factory, DateTime now)
    {
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(provider => provider.Now).Returns(now);
        return new WebScrapeService(factory, Mock.Of<ILogger<MetObsService>>(), dateTimeProvider.Object);
    }

    private static StubHttpClientFactory CreateFactory(string clientName, Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
    {
        return new StubHttpClientFactory(clientName, responseFactory);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private static string CreateForecastJson(string parameter, IReadOnlyCollection<double> values)
    {
        var timeValues = values.Select((_, index) => $"\"2025-01-0{index + 1}T00:00:00Z\"");
        var rangeValues = string.Join(",", values.Select(value => value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return $"{{\"domain\":{{\"axes\":{{\"t\":{{\"values\":[{string.Join(",", timeValues)}]}}}}}},\"parameters\":{{\"{parameter}\":{{\"description\":{{\"en\":null}}}}}},\"ranges\":{{\"{parameter}\":{{\"values\":[{rangeValues}]}}}}}}";
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory, IDisposable
    {
        private readonly string _clientName;
        private readonly HttpClient _client;
        private readonly StubHttpMessageHandler _handler;

        public StubHttpClientFactory(string clientName, Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        {
            _clientName = clientName;
            _handler = new StubHttpMessageHandler(responseFactory);
            _client = new HttpClient(_handler, disposeHandler: false);
            LastRequestUriGetter = () => _handler.LastRequestUri;
        }

        private Func<Uri?> LastRequestUriGetter { get; }
        public Uri? LastRequestUri => LastRequestUriGetter();

        public HttpClient CreateClient(string name) => name == _clientName
            ? _client
            : throw new InvalidOperationException($"Unexpected HttpClient name: {name}");

        public void Dispose()
        {
            _client.Dispose();
            _handler.Dispose();
        }
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return Task.FromResult(responseFactory(request));
        }
    }
}
