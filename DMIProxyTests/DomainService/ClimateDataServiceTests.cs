using DMIProxy.DomainService;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;
using static DMIProxyTests.DomainService.HttpClientTestHelper;

namespace DMIProxyTests.DomainService;

[TestClass]
public class ClimateDataServiceTests
{
    [TestMethod]
    public async Task DeserializesResponseAndBuildsQuery()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json(/*lang=json,strict*/ """{"type":"FeatureCollection","features":[],"numberReturned":0,"timeStamp":"2025-01-01T00:00:00Z","links":[]}""")
        });
        var service = CreateService(factory);

        var result = await service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100);

        Assert.IsEmpty(result.Features);
        Assert.IsNotNull(factory.LastRequestUri);
        Assert.AreEqual("?parameterId=mean_temp&limit=100&qcStatus=manual&timeResolution=day", factory.LastRequestUri.Query);
    }

    [TestMethod]
    public async Task NullPayload_ThrowsInvalidDataException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json("null")
        });
        var service = CreateService(factory);

        var exception = await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
            service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100));
        Assert.AreEqual("No response from DMI-ClimateData", exception.Message);
    }

    [TestMethod]
    public async Task DeserializesPropertyNamesWithoutCaseSensitivity()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = Json(/*lang=json,strict*/ """{"Type":"FeatureCollection","Features":[],"NumberReturned":3,"TimeStamp":"2025-01-01T00:00:00Z","Links":[]}""")
        });
        var service = CreateService(factory);

        var result = await service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100);

        Assert.AreEqual("FeatureCollection", result.Type);
        Assert.AreEqual(3, result.NumberReturned);
    }

    [TestMethod]
    public async Task NonSuccessResponse_ThrowsHttpRequestException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var service = CreateService(factory);

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            service.GetParameterId(IClimateDataService.ParameterId.mean_temp, 100));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
    }

    [TestMethod]
    public void NullHttpClientFactory_ThrowsArgumentNullException() => Assert.ThrowsExactly<ArgumentNullException>(() =>
        new ClimateDataService(null!, Mock.Of<ILogger<ClimateDataService>>()));

    [TestMethod]
    public void NullLogger_ThrowsArgumentNullException()
    {
        using var factory = CreateFactory("DmiClient", _ => new HttpResponseMessage(HttpStatusCode.OK));

        _ = Assert.ThrowsExactly<ArgumentNullException>(() => new ClimateDataService(factory, null!));
    }

    private static ClimateDataService CreateService(IHttpClientFactory factory) =>
        new(factory, Mock.Of<ILogger<ClimateDataService>>());
}
