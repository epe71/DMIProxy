using DMIProxy.Contract;

namespace DMIProxy.ApplicationService;

public interface IMetObsApplicationService
{
    Task<RainDto> GetRain(string stationId);
}
