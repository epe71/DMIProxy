using DMIProxy.Contract;

namespace DMIProxy.ApplicationService
{
    public interface IClimateDataApplicationService
    {
        Task<HomeAssistantDto> GetHeatingDegreeDays();
        Task<HomeAssistantDto> GetAverageHeatingDegreeDays(int numberOfYears);
        Task<HomeAssistantDto> GetMeanTemperature(string stationId);
    }
}