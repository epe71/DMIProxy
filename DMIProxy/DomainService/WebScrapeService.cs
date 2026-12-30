using DMIProxy.BusinessEntity;
using System.Text.Json;

namespace DMIProxy.DomainService;

public class WebScrapeService : IWebScrapeService
{
    private readonly Uri _baseUrl;
    private readonly ILogger<WebScrapeService> _logger;
    private readonly IDateTimeProvider _dateTimeProvider;

    private readonly HttpClient _httpClient;

    public WebScrapeService(
        IHttpClientFactory httpClientFactory,
        ILogger<WebScrapeService> logger,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(dateTimeProvider);
        ArgumentNullException.ThrowIfNull(configuration);

        var baseUrl = configuration["Dmi:WebScrapeBaseUrl"];
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException("Dmi:WebScrapeBaseUrl must be configured as an absolute URI.");
        }

        _baseUrl = uri;
        _httpClient = httpClientFactory.CreateClient("LongTimeOutClient");
        _logger = logger;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<TextForecast> GetWeatherForecast(string stationId)
    {
        try
        {
            var dmiUri = new Uri(_baseUrl, Uri.EscapeDataString(stationId));
            var response = await _httpClient.GetAsync(dmiUri);
            _ = response.EnsureSuccessStatusCode();
            var jsonResponse = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(jsonResponse);
            var regionalForecast = doc.RootElement.GetProperty("regionalForecast");
            return ParseJson(regionalForecast);
        }
        catch (Exception ex) when (ex is HttpRequestException
            or TaskCanceledException
            or JsonException
            or KeyNotFoundException
            or InvalidOperationException)
        {
            _logger.LogError(ex, "Error getting weather forecast for station id {StationId}", stationId);
            return new TextForecast();
        }
    }

    private TextForecast ParseJson(JsonElement regionalForecast)
    {
        var valid = regionalForecast.GetProperty("valid").GetString() ?? string.Empty;
        var headline = regionalForecast.GetProperty("headline").GetString() ?? string.Empty;
        var forecast = regionalForecast.GetProperty("weatherForecast").GetString() ?? string.Empty;

        return new TextForecast()
        {
            TimeStamp = _dateTimeProvider.Now,
            Valid = valid,
            Headline = headline,
            Forecast = forecast
        };
    }
}
