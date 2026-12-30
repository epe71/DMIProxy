using DMIProxy.Contract;

namespace DMIProxy.ApplicationService
{
    public interface IEdrApplicationService
    {
        Task<HomeAssistantDto> GetEdrForecast(string forecastParameter);
    }
}