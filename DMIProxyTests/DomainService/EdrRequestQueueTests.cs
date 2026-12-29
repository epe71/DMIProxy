using DMIProxy.DomainService;
using System.Diagnostics;
using System.Net;

namespace DMIProxyTests.DomainService;

[TestClass]
public class EdrRequestQueueTests
{
    [TestMethod]
    public async Task SendAsync_QueuesRequestsUntilMinimumIntervalHasElapsed()
    {
        using var queue = new EdrRequestPacer(TimeSpan.FromMilliseconds(50));
        using var handler = new EdrRequestQueueHandler(queue)
        {
            InnerHandler = new SuccessfulHandler()
        };
        using var client = new HttpClient(handler);
        var stopwatch = Stopwatch.StartNew();

        var firstRequest = client.GetAsync(new Uri("https://opendataapi.dmi.dk/first"), TestContext.CancellationToken);
        var secondRequest = client.GetAsync(new Uri("https://opendataapi.dmi.dk/second"), TestContext.CancellationToken);
        using var firstResponse = await firstRequest;
        using var secondResponse = await secondRequest;

        Assert.AreEqual(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(35), stopwatch.Elapsed);
    }

    public TestContext TestContext { get; set; } = null!;

    private sealed class SuccessfulHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
