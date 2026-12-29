using DMIProxy.Contract;

namespace DMIProxy.ApplicationService;

public interface IWeatherForecastService
{
    Task<ForecastMessageDTO> GetWeatherForecast(string stationId);
}
