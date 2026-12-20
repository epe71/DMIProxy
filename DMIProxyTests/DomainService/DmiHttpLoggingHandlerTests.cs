using DMIProxy;
using DMIProxy.DomainService;
using Microsoft.Extensions.Logging;
using Polly.RateLimit;
using System.Net;

namespace DMIProxyTests.DomainService;

[TestClass]
public class DmiHttpLoggingHandlerTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2025:Ensure tasks using IDisposable instances complete before disposal")]
    public async Task DmiHttpLoggingHandler_LogsDmiResponseWithRetryAfterAndCorrelationId()
    {
        var logger = new CapturingLogger<DmiHttpLoggingHandler>();
        using var innerHandler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(10));
            return Task.FromResult(response);
        });
        using var handler = new DmiHttpLoggingHandler(logger) { InnerHandler = innerHandler };
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://opendataapi.dmi.dk/v2/metObs/items");
        request.Headers.Add("X-Correlation-ID", "correlation-123");

        using var response = await client.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var log = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Warning, log.Level);
        StringAssert.Contains(log.Message, "EventType=DmiHttpResponse", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "ApiType=metObs", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "RetryAfterMs=10000", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "CorrelationId=correlation-123", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DmiHttpLoggingHandler_ExternalRequestPassesThroughWithoutLogging()
    {
        var logger = new CapturingLogger<DmiHttpLoggingHandler>();
        using var innerHandler = new ResponseHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var handler = new DmiHttpLoggingHandler(logger) { InnerHandler = innerHandler };
        using var client = new HttpClient(handler);

        using var response = await client.GetAsync(new Uri("https://example.com/data"), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsEmpty(logger.Entries);
    }

    [TestMethod]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2025:Ensure tasks using IDisposable instances complete before disposal")]
    public async Task DmiHttpLoggingHandler_LogsDateRetryAfter()
    {
        var logger = new CapturingLogger<DmiHttpLoggingHandler>();
        using var innerHandler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddSeconds(30));
            return Task.FromResult(response);
        });
        using var handler = new DmiHttpLoggingHandler(logger) { InnerHandler = innerHandler };
        using var client = new HttpClient(handler);

        using var response = await client.GetAsync(new Uri("https://opendataapi.dmi.dk/v2/metObs/items"), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        var log = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Warning, log.Level);
        StringAssert.Contains(log.Message, "RetryAfterDateUtc=", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "RetryAfterMs=", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DmiHttpLoggingHandler_LogsResponseWithoutRetryAfter()
    {
        var logger = new CapturingLogger<DmiHttpLoggingHandler>();
        using var innerHandler = new ResponseHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var handler = new DmiHttpLoggingHandler(logger) { InnerHandler = innerHandler };
        using var client = new HttpClient(handler);

        using var response = await client.GetAsync(new Uri("https://opendataapi.dmi.dk/v2"), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var log = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Information, log.Level);
        StringAssert.Contains(log.Message, "ApiType=unknown", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "EventType=DmiHttpResponse", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DmiHttpLoggingHandler_TransportFailureLogsAndRethrows()
    {
        var logger = new CapturingLogger<DmiHttpLoggingHandler>();
        using var innerHandler = new ResponseHandler((_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("network down")));
        using var handler = new DmiHttpLoggingHandler(logger) { InnerHandler = innerHandler };
        using var client = new HttpClient(handler);

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            client.GetAsync(new Uri("https://opendataapi.dmi.dk/v1/forecastedr/position"), TestContext.CancellationToken));

        var log = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Error, log.Level);
        StringAssert.Contains(log.Message, "EventType=DmiTransportFailure", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "ApiType=forecastedr", StringComparison.Ordinal);
        Assert.IsInstanceOfType<HttpRequestException>(log.Exception);
    }

    [TestMethod]
    public async Task DmiLocalRateLimitLoggingHandler_LogsDmiRejectionAndRethrows()
    {
        var policy = PollyConfiguration.GetRateLimitAndCircuitBreakerPolicy(maxCallPerMinute: 1);
        using (var allowed = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))))
        {
            Assert.AreEqual(HttpStatusCode.OK, allowed.StatusCode);
        }
        var rateLimitException = await Assert.ThrowsExactlyAsync<RateLimitRejectedException>(() =>
            policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));

        var logger = new CapturingLogger<DmiLocalRateLimitLoggingHandler>();
        using var innerHandler = new ResponseHandler((_, _) => Task.FromException<HttpResponseMessage>(rateLimitException));
        using var handler = new DmiLocalRateLimitLoggingHandler(logger) { InnerHandler = innerHandler };
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://opendataapi.dmi.dk/v2/climateData/items");
        request.Headers.Add("X-Correlation-ID", "local-limit-456");

        await Assert.ThrowsExactlyAsync<RateLimitRejectedException>(() => client.SendAsync(request, TestContext.CancellationToken));

        var log = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Warning, log.Level);
        StringAssert.Contains(log.Message, "EventType=LocalRateLimitRejection", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "ApiType=climateData", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "CorrelationId=local-limit-456", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task DmiLocalRateLimitLoggingHandler_UsesFallbackIdsWhenRequestHasNoMetadata()
    {
        var policy = PollyConfiguration.GetRateLimitAndCircuitBreakerPolicy(maxCallPerMinute: 1);
        using (var allowed = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))))
        {
            Assert.AreEqual(HttpStatusCode.OK, allowed.StatusCode);
        }
        var rateLimitException = await Assert.ThrowsExactlyAsync<RateLimitRejectedException>(() =>
            policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));

        var logger = new CapturingLogger<DmiLocalRateLimitLoggingHandler>();
        using var innerHandler = new ResponseHandler((_, _) => Task.FromException<HttpResponseMessage>(rateLimitException));
        using var handler = new DmiLocalRateLimitLoggingHandler(logger) { InnerHandler = innerHandler };
        using var client = new HttpClient(handler);

        await Assert.ThrowsExactlyAsync<RateLimitRejectedException>(() =>
            client.GetAsync(new Uri("https://opendataapi.dmi.dk/v2"), TestContext.CancellationToken));

        var log = logger.Entries.Single();
        StringAssert.Contains(log.Message, "ApiType=unknown", StringComparison.Ordinal);
        StringAssert.Contains(log.Message, "CorrelationId=", StringComparison.Ordinal);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception), exception));
        }
    }

    private sealed class ResponseHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return responseFactory(request, cancellationToken);
        }
    }
}
