using DMIProxy.DomainService;
using System.Net;
using static DMIProxyTests.DomainService.HttpClientTestHelper;

namespace DMIProxyTests.DomainService;

[TestClass]
public class EdrServiceTests
{
    [TestMethod]
    public async Task ConvertsForecastParameters()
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

        foreach (var (Parameter, Values, Expected) in cases)
        {
            using var factory = CreateFactory("EdrClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Json(CreateForecastJson(Parameter, Values))
            });
            var service = new EdrService(factory);

            var result = await service.GetEdrForecast([Parameter]);

            Assert.AreEqual(HttpStatusCode.OK, result.StatusCode);
            Assert.AreEqual(Parameter, result.Forecasts[0].Name);
            Assert.AreEqual(Parameter, result.Forecasts[0].Description);
            Assert.HasCount(Expected.Length, result.Forecasts[0].Data);
            for (var index = 0; index < Expected.Length; index++)
            {
                Assert.AreEqual(Expected[index], result.Forecasts[0].Data[index].Value, 0.0001);
            }
        }
    }

    [TestMethod]
    public async Task RateLimitResponse_ThrowsRateLimitExceptionWithRetryAfter()
    {
        using var factory = CreateFactory("EdrClient", _ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(15));
            return response;
        });
        var service = new EdrService(factory);

        var exception = await Assert.ThrowsExactlyAsync<DmiUpstreamRateLimitException>(() =>
            service.GetEdrForecast(["temperature-2m"]));

        Assert.AreEqual(TimeSpan.FromSeconds(15), exception.RetryAfter);
    }
}
