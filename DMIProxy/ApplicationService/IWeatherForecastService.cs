using DMIProxy.Contract;

namespace DMIProxy.ApplicationService;

public interface IWeatherForecastService
{
    Task<ForecastMessageDto> GetWeatherForecast(string stationId);
}
