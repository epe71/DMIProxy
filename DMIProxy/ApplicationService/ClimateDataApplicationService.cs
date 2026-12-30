using DMIProxy.Contract;
using DMIProxy.DomainService;
using System.Collections.ObjectModel;
using System.Globalization;
using ZiggyCreatures.Caching.Fusion;
using static DMIProxy.DomainService.IClimateDataService;

namespace DMIProxy.ApplicationService;

public class ClimateDataApplicationService(
    IClimateDataService climateDataService,
    ITimeSpanCalculator timeSpanCalculator,
    IFusionCache cache,
    ILogger<ClimateDataApplicationService> logger) : IClimateDataApplicationService
{
    private const string cacheKeyHeatingDegreeDays = "HeatingDegreeDays";
    private const string cacheKeyHeatingDegreeDaysAverage = "HeatingDegreeDaysAverage";
    private const string cacheKeyMeanTemp = "MeanTemp";

    public async Task<HomeAssistantDto> GetHeatingDegreeDays()
    {
        var expirationTime = timeSpanCalculator.FixTime([new TimeOnly(12, 10)]);
        var observation = await cache.GetOrSetAsync<HomeAssistantDto>(
            cacheKeyHeatingDegreeDays,
            async (_, _) => await GetHeatingDegreeDays_NoCache(),
            options => options.SetDuration(expirationTime)
        );

        return observation;
    }

    private async Task<HomeAssistantDto> GetHeatingDegreeDays_NoCache()
    {
        var observation = await climateDataService.GetParameterId(ParameterId.acc_heating_degree_days_17, 365);
        if (observation.Features.Count == 0)
        {
            logger.LogError("No climate data returned for parameter = heatingDegreesDays");
            return new HomeAssistantDto();
        }

        var dataPoints = observation.Features
            .Select(f => new PointDto
            {
                Date = f.Properties.From.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                Value = f.Properties.Value
            })
            .ToList();
        var homeAssistantDTO = new HomeAssistantDto
        {
            Name = "Accumulated heating degree days",
            Description = "Accumulated heating degree days with base 17°C for Denmark",
            Data = [with(dataPoints)]
        };

        return homeAssistantDTO;
    }

    public async Task<HomeAssistantDto> GetAverageHeatingDegreeDays(int numberOfYears)
    {
        if (numberOfYears is < 1 or > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(numberOfYears), "numberOfYears must be between 1 and 20 (inclusive).");
        }

        var cacheKey = $"{cacheKeyHeatingDegreeDaysAverage}_{numberOfYears}";
        var observation = await cache.GetOrSetAsync<HomeAssistantDto>(
           cacheKey,
           async (_, _) => await GetAverageHeatingDegreeDays_NoCache(numberOfYears)
        );

        return observation;
    }

    private async Task<HomeAssistantDto> GetAverageHeatingDegreeDays_NoCache(int numberOfYears)
    {
        var observation = await climateDataService.GetParameterId(ParameterId.acc_heating_degree_days_17, 365 * numberOfYears);
        if (observation.Features.Count == 0)
        {
            logger.LogError("No climate data returned for parameter = heatingDegreesDaysAverage");
            return new HomeAssistantDto();
        }

        var thisYear = DateTime.Now.Year;
        var dataPoints = observation.Features.GroupBy(f => f.Properties.From.DayOfYear)
            .Select(g => new PointDto
            {
                Date = new DateTime(thisYear, 1, 1, 0, 0, 0, DateTimeKind.Local).AddDays(g.Key - 1).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                Value = Math.Round(g.Average(f => f.Properties.Value), 1)
            })
            .OrderByDescending(x => x.Date)
            .ToList();

        var calculator = new SimpleMovingAverage(k: 7);
        var updatedDataPoints = new Collection<PointDto>();
        foreach (var point in dataPoints)
        {
            var sma = calculator.Update(point.Value);
            updatedDataPoints.Add(new PointDto
            {
                Date = point.Date,
                Value = Math.Round(sma, 1)
            });
        }

        var homeAssistantDTO = new HomeAssistantDto
        {
            Name = "average accumulated heating degree days",
            Description = $"{numberOfYears} year average of accumulated heating degree days with base 17°C",
            Data = updatedDataPoints
        };

        return homeAssistantDTO;
    }

    public async Task<HomeAssistantDto> GetMeanTemperature(string stationId)
    {
        var observation = await cache.GetOrSetAsync<HomeAssistantDto>(
            cacheKeyMeanTemp,
            async (_, _) => await GetMeanTemperature_NoCache(stationId)
        );

        return observation;
    }

    private async Task<HomeAssistantDto> GetMeanTemperature_NoCache(string stationId)
    {
        var observation = await climateDataService.GetParameterId(ParameterId.mean_temp, 100);
        if (observation.Features.Count == 0)
        {
            logger.LogError("No climate data returned for station = {StationId} and parameter = meanTemperatur", stationId);
            return new HomeAssistantDto();
        }

        var dataPoints = observation.Features
            .Where(f => f.Properties.Validity)
            .Select(f => new PointDto
            {
                Date = f.Properties.From.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                Value = f.Properties.Value
            })
            .ToList();
        var homeAssistantDTO = new HomeAssistantDto
        {
            Name = "Mean temperature",
            Description = $"Station id: {observation.Features.FirstOrDefault()?.Properties.StationId}",
            Data = [.. dataPoints]
        };

        return homeAssistantDTO;
    }
}
