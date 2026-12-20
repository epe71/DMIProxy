using DMIProxy.DomainService;
using System.Net;

namespace DMIProxyTests.DomainService;

[TestClass]
public class DmiUpstreamRateLimitExceptionTests
{
    [TestMethod]
    public void EnsureDmiSuccessStatusCode_429WithDelta_ThrowsRateLimitException()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));

        var exception = Assert.ThrowsExactly<DmiUpstreamRateLimitException>(() => response.EnsureDmiSuccessStatusCode());

        Assert.AreEqual(HttpStatusCode.TooManyRequests, exception.StatusCode);
        Assert.AreEqual(TimeSpan.FromSeconds(30), exception.RetryAfter);
    }

    [TestMethod]
    public void EnsureDmiSuccessStatusCode_429WithPastDate_ClampsRetryAfterToZero()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddMinutes(-1));

        var exception = Assert.ThrowsExactly<DmiUpstreamRateLimitException>(() => response.EnsureDmiSuccessStatusCode());

        Assert.AreEqual(TimeSpan.Zero, exception.RetryAfter);
    }

    [TestMethod]
    public void EnsureDmiSuccessStatusCode_Non429SuccessfulResponse_DoesNotThrow()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.NoContent);

        response.EnsureDmiSuccessStatusCode();
    }

    [TestMethod]
    public void EnsureDmiSuccessStatusCode_Non429Failure_ThrowsHttpRequestException()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var exception = Assert.ThrowsExactly<HttpRequestException>(() => response.EnsureDmiSuccessStatusCode());

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
    }

    [TestMethod]
    public void EnsureDmiSuccessStatusCode_NullResponse_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => DmiHttpResponseExtensions.EnsureDmiSuccessStatusCode(null!));
    }
}
