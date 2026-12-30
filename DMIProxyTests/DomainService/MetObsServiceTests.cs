using DMIProxy.DomainService;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;
using static DMIProxyTests.DomainService.HttpClientTestHelper;

namespace DMIProxyTests.DomainService;

[TestClass]
public class MetObsServiceTests
{
    [TestMethod]
    public async Task DeserializesResponseAndEscapesStationId()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json(/*lang=json,strict*/ """{"type":"FeatureCollection","features":[],"numberReturned":0,"timeStamp":"2025-01-01T00:00:00Z","links":[]}""")
        });
        var service = CreateService(factory);

        var result = await service.GetRain("station 1&2");

        Assert.IsEmpty(result.Features);
        Assert.Contains("stationId=station%201%262", factory.LastRequestUri!.Query, StringComparison.Ordinal);
        Assert.Contains("period=latest-month", factory.LastRequestUri.Query, StringComparison.Ordinal);
        Assert.Contains("parameterId=precip_past1h", factory.LastRequestUri.Query, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task NullPayload_ThrowsInvalidDataException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("null")
        });
        var service = CreateService(factory);

        _ = await Assert.ThrowsExactlyAsync<InvalidDataException>(() => service.GetRain("station-1"));
    }

    [TestMethod]
    public async Task DeserializesPropertyNamesWithoutCaseSensitivity()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json(/*lang=json,strict*/ """{"Type":"FeatureCollection","Features":[],"NumberReturned":3,"TimeStamp":"2025-01-01T00:00:00Z","Links":[]}""")
        });
        var service = CreateService(factory);

        var result = await service.GetRain("station-1");

        Assert.AreEqual("FeatureCollection", result.Type);
        Assert.AreEqual(3, result.NumberReturned);
    }

    [TestMethod]
    public async Task NonSuccessResponse_ThrowsHttpRequestException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var service = CreateService(factory);

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => service.GetRain("station-1"));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
    }

    [TestMethod]
    public void NullHttpClientFactory_ThrowsArgumentNullException() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => new MetObsService(null!, Mock.Of<ILogger<MetObsService>>()));

    [TestMethod]
    public void NullLogger_ThrowsArgumentNullException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK));

        _ = Assert.ThrowsExactly<ArgumentNullException>(() => new MetObsService(factory, null!));
    }

    private static MetObsService CreateService(IHttpClientFactory factory) =>
        new(factory, Mock.Of<ILogger<MetObsService>>());
}
