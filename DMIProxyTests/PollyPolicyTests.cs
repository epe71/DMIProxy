using DMIProxy;
using Moq;
using Moq.Protected;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Polly.RateLimit;
using System.Net;

namespace DMIProxyTests;

[TestClass]
public class PollyPolicyTests
{
    [TestMethod]
    [DataRow(HttpStatusCode.RequestTimeout)]
    [DataRow(HttpStatusCode.InternalServerError)]
    [DataRow(HttpStatusCode.ServiceUnavailable)]
    public async Task RetryPolicy_ShouldRetry_OnStatusCode(HttpStatusCode simulatedHttpStatusCode)
    {
        // Arrange
        IAsyncPolicy<HttpResponseMessage> retryPolicy = PollyConfiguration.GetRetryPolicy(2, 3);
        int retryCount = 0;

        // Mock HTTP handler to simulate responses
        var httpResponseRetry = new HttpResponseMessage(simulatedHttpStatusCode);
        var httpResponseSuccess = new HttpResponseMessage(HttpStatusCode.OK);
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock
            .Protected() // Access protected members
            .SetupSequence<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(httpResponseRetry)
            .ReturnsAsync(httpResponseSuccess);

        var httpClient = new HttpClient(handlerMock.Object);

        // Act
        using var result = await retryPolicy.ExecuteAsync(async () =>
        {
            retryCount++;
            return await httpClient.GetAsync(new Uri("http://example.com"), TestContext.CancellationToken);
        });

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, result.StatusCode, "The final response should be OK.");
        Assert.AreEqual(2, retryCount, "First call should fail then retry once before succeeding.");
        httpClient.Dispose();
        httpResponseRetry.Dispose();
        httpResponseSuccess.Dispose();
    }

    [TestMethod]
    [DataRow(HttpStatusCode.TooManyRequests)]
    [DataRow(HttpStatusCode.Unauthorized)]
    public async Task RetryPolicy_NoRetry(HttpStatusCode simulatedHttpStatusCode)
    {
        // Arrange
        IAsyncPolicy<HttpResponseMessage> retryPolicy = PollyConfiguration.GetRetryPolicy(2);
        int retryCount = 0;

        // Mock HTTP handler to simulate responses
        var httpResponse = new HttpResponseMessage(simulatedHttpStatusCode);
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock
            .Protected() // Access protected members
            .Setup<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(httpResponse);

        var httpClient = new HttpClient(handlerMock.Object);

        // Act
        using var result1 = await retryPolicy.ExecuteAsync(async () =>
        {
            retryCount++;
            return await httpClient.GetAsync(new Uri("http://example.com"), TestContext.CancellationToken);
        });
        // Assert
        Assert.AreEqual(simulatedHttpStatusCode, result1.StatusCode, "The original response should be returned.");
        Assert.AreEqual(1, retryCount, "Non-transient responses should not be retried.");
        httpClient.Dispose();
        httpResponse.Dispose();
    }

    [TestMethod]
    [DataRow(HttpStatusCode.RequestTimeout, true)]
    [DataRow(HttpStatusCode.InternalServerError, true)]
    [DataRow(HttpStatusCode.TooManyRequests, true)]
    [DataRow(HttpStatusCode.ServiceUnavailable, true)]
    [DataRow(HttpStatusCode.Unauthorized, false)]
    public async Task CircuitBreakerPolicy_OpensOnlyAfterHandledFailures(HttpStatusCode simulatedHttpStatusCode, bool expectedOpen)
    {
        // Arrange
        IAsyncPolicy<HttpResponseMessage> circuitBreakerPolicy = PollyConfiguration.GetCircuitBreakerPolicy(2);

        // Mock HTTP handler to simulate responses
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock
            .Protected() // Access protected members
            .Setup<Task<HttpResponseMessage>>("SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .Returns(() => Task.FromResult(CreateResponse(simulatedHttpStatusCode)));

        using var httpClient = new HttpClient(handlerMock.Object);

        using var response1 = await circuitBreakerPolicy.ExecuteAsync(() => httpClient.GetAsync(new Uri("http://example.com"), TestContext.CancellationToken));
        Assert.AreEqual(simulatedHttpStatusCode, response1.StatusCode, "First request should return the simulated response.");

        using var response2 = await circuitBreakerPolicy.ExecuteAsync(() => httpClient.GetAsync(new Uri("http://example.com"), TestContext.CancellationToken));
        Assert.AreEqual(simulatedHttpStatusCode, response2.StatusCode, "Second request should return the simulated response.");

        if (expectedOpen)
        {
            await Assert.ThrowsAsync<BrokenCircuitException>(() =>
                circuitBreakerPolicy.ExecuteAsync(() => httpClient.GetAsync(new Uri("http://example.com"), TestContext.CancellationToken)));
        }
        else
        {
            using var response3 = await circuitBreakerPolicy.ExecuteAsync(() => httpClient.GetAsync(new Uri("http://example.com"), TestContext.CancellationToken));
            Assert.AreEqual(simulatedHttpStatusCode, response3.StatusCode);
        }
    }

    [TestMethod]
    public async Task RateLimitPolicies_AreIndependent()
    {
        IAsyncPolicy<HttpResponseMessage> edrPolicy = PollyConfiguration.GetRateLimitAndCircuitBreakerPolicy(maxCallPerMinute: 1);
        IAsyncPolicy<HttpResponseMessage> otherDmiPolicy = PollyConfiguration.GetRateLimitAndCircuitBreakerPolicy(maxCallPerMinute: 1);

        using var edrResponse = await edrPolicy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        edrResponse.EnsureSuccessStatusCode();
        await Assert.ThrowsExactlyAsync<RateLimitRejectedException>(async () =>
        {
            using var rejectedResponse = await edrPolicy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        });

        using var otherDmiResponse = await otherDmiPolicy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        otherDmiResponse.EnsureSuccessStatusCode();
        await Assert.ThrowsExactlyAsync<RateLimitRejectedException>(async () =>
        {
            using var rejectedResponse = await otherDmiPolicy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        });
    }

    [TestMethod]
    public async Task CircuitBreakerPolicy_LogsBreakHalfOpenAndReset()
    {
        var logger = new CapturingLogger();
        IAsyncPolicy<HttpResponseMessage> policy = PollyConfiguration.GetCircuitBreakerPolicy(
            handledEventsAllowedBeforeBreaking: 1,
            durationOfBreak: TimeSpan.FromMilliseconds(30),
            logger: logger);

        using var failure = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        await Assert.ThrowsAsync<BrokenCircuitException>(() =>
            policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));
        await Task.Delay(TimeSpan.FromMilliseconds(60), TestContext.CancellationToken);
        using var success = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

        Assert.AreEqual(HttpStatusCode.OK, success.StatusCode);
        Assert.AreEqual(LogLevel.Warning, logger.Entries[0].Level);
        StringAssert.Contains(logger.Entries[0].Message, "Circuit broken", StringComparison.Ordinal);
        Assert.AreEqual(LogLevel.Information, logger.Entries[1].Level);
        StringAssert.Contains(logger.Entries[1].Message, "half-open", StringComparison.Ordinal);
        Assert.AreEqual(LogLevel.Information, logger.Entries[2].Level);
        StringAssert.Contains(logger.Entries[2].Message, "Circuit reset", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task CircuitBreakerPolicy_LogsExceptionMessageWhenFailureIsException()
    {
        var logger = new CapturingLogger();
        IAsyncPolicy<HttpResponseMessage> policy = PollyConfiguration.GetCircuitBreakerPolicy(
            handledEventsAllowedBeforeBreaking: 1,
            durationOfBreak: TimeSpan.FromSeconds(1),
            logger: logger);

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            policy.ExecuteAsync(() => Task.FromException<HttpResponseMessage>(new HttpRequestException("upstream offline"))));

        Assert.AreEqual(LogLevel.Warning, logger.Entries[0].Level);
        StringAssert.Contains(logger.Entries[0].Message, "upstream offline", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task RateLimitAndCircuitBreakerPolicy_LogsUpstream429AsCircuitFailure()
    {
        var logger = new CapturingLogger();
        IAsyncPolicy<HttpResponseMessage> policy = PollyConfiguration.GetRateLimitAndCircuitBreakerPolicy(
            maxCallPerMinute: 100,
            handledEventsAllowedBeforeBreaking: 1,
            durationOfBreak: TimeSpan.FromMilliseconds(30),
            logger: logger);

        using var response = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));

        Assert.AreEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.AreEqual(LogLevel.Warning, logger.Entries[0].Level);
        StringAssert.Contains(logger.Entries[0].Message, "TooManyRequests", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task RateLimitAndCircuitBreakerPolicy_LogsExceptionDetails()
    {
        var logger = new CapturingLogger();
        IAsyncPolicy<HttpResponseMessage> policy = PollyConfiguration.GetRateLimitAndCircuitBreakerPolicy(
            maxCallPerMinute: 60000,
            handledEventsAllowedBeforeBreaking: 1,
            durationOfBreak: TimeSpan.FromMilliseconds(30),
            logger: logger);

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            policy.ExecuteAsync(() => Task.FromException<HttpResponseMessage>(new HttpRequestException("upstream offline"))));

        Assert.AreEqual(LogLevel.Warning, logger.Entries[0].Level);
        StringAssert.Contains(logger.Entries[0].Message, "upstream offline", StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task RateLimitAndCircuitBreakerPolicy_LogsRecoveryAfterBreakDuration()
    {
        var logger = new CapturingLogger();
        IAsyncPolicy<HttpResponseMessage> policy = PollyConfiguration.GetRateLimitAndCircuitBreakerPolicy(
            maxCallPerMinute: 60000,
            handledEventsAllowedBeforeBreaking: 1,
            durationOfBreak: TimeSpan.FromMilliseconds(30),
            logger: logger);

        using var failure = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        await Task.Delay(TimeSpan.FromMilliseconds(5), TestContext.CancellationToken);
        await Assert.ThrowsAsync<BrokenCircuitException>(() =>
            policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))));
        await Task.Delay(TimeSpan.FromMilliseconds(60), TestContext.CancellationToken);
        using var success = await policy.ExecuteAsync(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

        Assert.AreEqual(HttpStatusCode.OK, success.StatusCode);
        Assert.AreEqual(LogLevel.Warning, logger.Entries[0].Level);
        Assert.AreEqual(LogLevel.Information, logger.Entries[1].Level);
        StringAssert.Contains(logger.Entries[1].Message, "half-open", StringComparison.Ordinal);
        Assert.AreEqual(LogLevel.Information, logger.Entries[2].Level);
        StringAssert.Contains(logger.Entries[2].Message, "Circuit reset", StringComparison.Ordinal);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }

    private static HttpResponseMessage CreateResponse(HttpStatusCode statusCode) => new(statusCode);

    public TestContext TestContext { get; set; }
}
