using System.Text;

namespace DMIProxyTests.DomainService;

internal static class HttpClientTestHelper
{
    public static StubHttpClientFactory CreateFactory(string clientName, Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
    {
        return new StubHttpClientFactory(clientName, responseFactory);
    }

    public static StringContent Json(string json)
    {
        return new StringContent(json, Encoding.UTF8, "application/json");
    }

    public static string CreateForecastJson(string parameter, IReadOnlyCollection<double> values)
    {
        var timeValues = values.Select((_, index) => $"\"2025-01-0{index + 1}T00:00:00Z\"");
        var rangeValues = string.Join(",", values.Select(value => value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return $"{{\"domain\":{{\"axes\":{{\"t\":{{\"values\":[{string.Join(",", timeValues)}]}}}}}},\"parameters\":{{\"{parameter}\":{{\"description\":{{\"en\":null}}}}}},\"ranges\":{{\"{parameter}\":{{\"values\":[{rangeValues}]}}}}}}";
    }
}

internal sealed class StubHttpClientFactory : IHttpClientFactory, IDisposable
{
    private readonly string _clientName;
    private readonly HttpClient _client;
    private readonly StubHttpMessageHandler _handler;

    public StubHttpClientFactory(string clientName, Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
    {
        _clientName = clientName;
        _handler = new StubHttpMessageHandler(responseFactory);
        _client = new HttpClient(_handler, disposeHandler: false);
    }

    public Uri? LastRequestUri => _handler.LastRequestUri;

    public HttpClient CreateClient(string name)
    {
        return name == _clientName
            ? _client
            : throw new InvalidOperationException($"Unexpected HttpClient name: {name}");
    }

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }
}

internal sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
{
    public Uri? LastRequestUri { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequestUri = request.RequestUri;
        return Task.FromResult(responseFactory(request));
    }
}
