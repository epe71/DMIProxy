using DMIProxy.Contract;
using DMIProxy.DomainService;
using System.Collections.ObjectModel;
using ZiggyCreatures.Caching.Fusion;

namespace DMIProxy.ApplicationService;

/// <summary>
/// Service for retrieving EDR forecast data and caching it for efficient access. The service uses an underlying
/// IEdrService to fetch the forecast data and an IFusionCache to store the results, reducing the need for frequent
/// calls to the external service. The cache is configured with a duration of 6 hours and includes fail-safe options
/// to ensure that stale data can be served if the external service is temporarily unavailable. Logging is included
/// to track the retrieval and caching of forecast data.
/// </summary>
public class EdrApplicationService(
    IEdrService edrService,
    IFusionCache cache,
    EdrStatusHistory statusHistory,
    ILogger<EdrApplicationService> logger) : IEdrApplicationService
{
    private const int CacheDurationHours = 6;
    private readonly FusionCacheEntryOptions CacheOptions = CreateCacheOptions();

    public async Task<HomeAssistantDTO> GetEdrForecast(string forecastParameter)
    {
        var forecastParameters = BatchForecastParameters(forecastParameter);
        var fallback = new HomeAssistantDTO { Name = forecastParameter, Description = "No data ready right now" };
        var forecastDtos = await cache.GetOrSetAsync<Collection<HomeAssistantDTO>>(
            GetBatchCacheKey(forecastParameters),
            async (_, _) => await GetEdrForecast_NoCache(forecastParameters, forecastParameter),
            new Collection<HomeAssistantDTO>(),
            CacheOptions
        );

        return forecastDtos.FirstOrDefault(dto => dto.Name == forecastParameter)
            ?? (forecastDtos.Count == 0
                ? fallback
                : throw new InvalidOperationException("Forecast data not saved in cache after update"));
    }

    private async Task<Collection<HomeAssistantDTO>> GetEdrForecast_NoCache(
        Collection<string> forecastParameters,
        string requestedParameter)
    {
        Collection<HomeAssistantDTO>? forecastDtos;
        try
        {
            var result = await edrService.GetEdrForecast(forecastParameters);
            await statusHistory.AddAsync((int)result.StatusCode);
            forecastDtos = result.Forecasts;
        }
        catch (HttpRequestException exception)
        {
            await statusHistory.AddAsync(exception.StatusCode is { } statusCode ? (int)statusCode : 0);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "An error occurred while retrieving EDR forecast data for parameter: {Parameter}", requestedParameter);
            await statusHistory.AddAsync(0);
            throw;
        }

        if (forecastDtos == null || forecastDtos.Count == 0)
        {
            var errorMsg = $"Failed to retrieve forecast data: {requestedParameter}";
            throw new InvalidOperationException(errorMsg);
        }

        foreach (var dto in forecastDtos)
        {
            await cache.SetAsync($"EDR-{dto.Name}", dto, CacheOptions);
            logger.LogInformation("Forecast data for {Parameter}: {Description}", dto.Name, dto.Description);
        }

        return forecastDtos;
    }

    private static string GetBatchCacheKey(Collection<string> forecastParameters)
    {
        return $"EDR-Batch-{string.Join(",", forecastParameters)}";
    }

    private static Collection<string> BatchForecastParameters(string forecastParameter)
    {
        Collection<string> tempWindPressure = ["temperature-2m", "relative-humidity-2m", "wind-speed", "gust-wind-speed-10m", "wind-dir", "pressure-sealevel"];
        Collection<string> cloud = ["fraction-of-cloud-cover", "cloud-transmittance", "global-radiation-flux", "total-precipitation", "visibility"];

        return tempWindPressure.Contains(forecastParameter)
            ? tempWindPressure
            : cloud.Contains(forecastParameter) ? cloud : [forecastParameter];
    }

    private static FusionCacheEntryOptions CreateCacheOptions()
    {
        var options = new FusionCacheEntryOptions()
            .SetDuration(TimeSpan.FromHours(CacheDurationHours))
            .SetFailSafe(true, TimeSpan.FromHours(CacheDurationHours + 4), TimeSpan.FromMinutes(2))
            .SetFactoryTimeouts(TimeSpan.FromSeconds(1));

        options.JitterMaxDuration = TimeSpan.FromMinutes(15);
        return options;
    }
}
