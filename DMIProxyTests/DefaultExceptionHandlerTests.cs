using DMIProxy;
using DMIProxy.DomainService;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Polly;
using Polly.RateLimit;
using System.Net;
using System.Text.Json;

namespace DMIProxyTests;

[TestClass]
public class DefaultExceptionHandlerTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task TryHandleAsync_LocalRateLimit_Returns429ProblemAndRetryAfter()
    {
        var exception = await CreateRateLimitRejectedException();
        var context = CreateContext("POST", "/api/rain");
        var handler = new DefaultExceptionHandler(NullLogger<DefaultExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, exception, TestContext.CancellationToken);

        var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(exception.RetryAfter.TotalSeconds));
        Assert.IsTrue(handled);
        Assert.AreEqual((int)HttpStatusCode.TooManyRequests, context.Response.StatusCode);
        Assert.AreEqual(retryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture), context.Response.Headers.RetryAfter.ToString());
        var problem = await ReadProblemDetails(context);
        Assert.AreEqual((int)HttpStatusCode.TooManyRequests, problem.Status);
        Assert.AreEqual(nameof(RateLimitRejectedException), problem.Type);
        Assert.AreEqual("DMIProxy rate limit exceeded", problem.Title);
        Assert.AreEqual($"Retry the request after {retryAfterSeconds} seconds.", problem.Detail);
        Assert.AreEqual("POST /api/rain", problem.Instance);
    }

    [TestMethod]
    public async Task TryHandleAsync_UpstreamRateLimitWithRetryAfter_Returns503Problem()
    {
        var context = CreateContext("GET", "/MetObs/Rain/06072");
        var handler = new DefaultExceptionHandler(NullLogger<DefaultExceptionHandler>.Instance);
        var exception = new DmiUpstreamRateLimitException(TimeSpan.FromMilliseconds(1200));

        var handled = await handler.TryHandleAsync(context, exception, TestContext.CancellationToken);

        Assert.IsTrue(handled);
        Assert.AreEqual((int)HttpStatusCode.ServiceUnavailable, context.Response.StatusCode);
        Assert.AreEqual("2", context.Response.Headers.RetryAfter.ToString());
        var problem = await ReadProblemDetails(context);
        Assert.AreEqual((int)HttpStatusCode.ServiceUnavailable, problem.Status);
        Assert.AreEqual(nameof(DmiUpstreamRateLimitException), problem.Type);
        Assert.AreEqual("DMI temporarily rate limited this service", problem.Title);
        Assert.AreEqual("Retry the request after 2 seconds.", problem.Detail);
        Assert.AreEqual("GET /MetObs/Rain/06072", problem.Instance);
    }

    [TestMethod]
    public async Task TryHandleAsync_UpstreamRateLimitWithoutRetryAfter_OmitsHeader()
    {
        var context = CreateContext("GET", "/MetObs/Rain/06072");
        var handler = new DefaultExceptionHandler(NullLogger<DefaultExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, new DmiUpstreamRateLimitException(null), TestContext.CancellationToken);

        Assert.IsTrue(handled);
        Assert.AreEqual((int)HttpStatusCode.ServiceUnavailable, context.Response.StatusCode);
        Assert.IsFalse(context.Response.Headers.ContainsKey("Retry-After"));
        var problem = await ReadProblemDetails(context);
        Assert.AreEqual("DMI did not provide a Retry-After value. Retry later.", problem.Detail);
    }

    [TestMethod]
    public async Task TryHandleAsync_UnexpectedException_Returns500Problem()
    {
        var context = CreateContext("GET", "/api/test");
        var handler = new DefaultExceptionHandler(NullLogger<DefaultExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("unexpected"), TestContext.CancellationToken);

        Assert.IsTrue(handled);
        Assert.AreEqual((int)HttpStatusCode.InternalServerError, context.Response.StatusCode);
        var problem = await ReadProblemDetails(context);
        Assert.AreEqual((int)HttpStatusCode.InternalServerError, problem.Status);
        Assert.AreEqual(nameof(InvalidOperationException), problem.Type);
        Assert.AreEqual("An unexpected error occurred", problem.Title);
        Assert.AreEqual("unexpected", problem.Detail);
        Assert.AreEqual("GET /api/test", problem.Instance);
    }

    [TestMethod]
    public async Task TryHandleAsync_NullHttpContext_ThrowsArgumentNullException()
    {
        var handler = new DefaultExceptionHandler(NullLogger<DefaultExceptionHandler>.Instance);

        _ = await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            handler.TryHandleAsync(null!, new InvalidOperationException("test"), TestContext.CancellationToken).AsTask());
    }

    [TestMethod]
    public async Task TryHandleAsync_NullException_ThrowsArgumentNullException()
    {
        var handler = new DefaultExceptionHandler(NullLogger<DefaultExceptionHandler>.Instance);

        _ = await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            handler.TryHandleAsync(new DefaultHttpContext(), null!, TestContext.CancellationToken).AsTask());
    }

    [TestMethod]
    public async Task TryHandleAsync_CanceledToken_ThrowsOperationCanceledException()
    {
        var handler = new DefaultExceptionHandler(NullLogger<DefaultExceptionHandler>.Instance);
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        _ = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            handler.TryHandleAsync(new DefaultHttpContext(), new InvalidOperationException("test"), cancellationTokenSource.Token).AsTask());
    }

    private static DefaultHttpContext CreateContext(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }

    private async Task<ProblemDetails> ReadProblemDetails(HttpContext context)
    {
        context.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            context.Response.Body,
            cancellationToken: TestContext.CancellationToken);
        return problem ?? throw new InvalidOperationException("Problem details response was empty.");
    }

    private static async Task<RateLimitRejectedException> CreateRateLimitRejectedException()
    {
        var policy = Policy.RateLimitAsync<HttpResponseMessage>(1, TimeSpan.FromMinutes(1));
        using var allowedResponse = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        return await Assert.ThrowsExactlyAsync<RateLimitRejectedException>(() =>
            policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));
    }
}
