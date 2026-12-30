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

    public async Task<HomeAssistantDto> GetEdrForecast(string forecastParameter)
    {
        var forecastParameters = BatchForecastParameters(forecastParameter);
        var fallback = new HomeAssistantDto { Name = forecastParameter, Description = "No data ready right now" };
        var forecastDtos = await cache.GetOrSetAsync<Collection<HomeAssistantDto>>(
            GetBatchCacheKey(forecastParameters),
            async (_, _) => await GetEdrForecast_NoCache(forecastParameters, forecastParameter),
            new Collection<HomeAssistantDto>(),
            CacheOptions
        );

        var forecastDto = forecastDtos.FirstOrDefault(dto => dto.Name == forecastParameter);

        return (forecastDto, forecastDtos.Count) switch
        {
            ({ } dto, _) => dto,
            (_, 0) => fallback,
            _ => throw new InvalidOperationException("Forecast data not saved in cache after update")
        };
    }

    private async Task<Collection<HomeAssistantDto>> GetEdrForecast_NoCache(
        Collection<string> forecastParameters,
        string requestedParameter)
    {
        Collection<HomeAssistantDto>? forecastDtos;
        try
        {
            var result = await edrService.GetEdrForecast(forecastParameters);
            await statusHistory.AddAsync((int)result.StatusCode);
            forecastDtos = result.Forecasts;
        }
        catch (HttpRequestException exception)
        {
            await statusHistory.AddAsync(exception.StatusCode is { } statusCode ? (int)statusCode : 0);
            throw new InvalidOperationException(
                $"The EDR forecast request failed for parameter '{requestedParameter}'.",
                exception);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "An error occurred while retrieving EDR forecast data for parameter: {Parameter}", requestedParameter);
            await statusHistory.AddAsync(0);
            throw new InvalidOperationException(
                $"Failed to retrieve EDR forecast data for parameter '{requestedParameter}'.",
                exception);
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

        return forecastParameter switch
        {
            var parameter when tempWindPressure.Contains(parameter) => tempWindPressure,
            var parameter when cloud.Contains(parameter) => cloud,
            _ => [forecastParameter]
        };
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
