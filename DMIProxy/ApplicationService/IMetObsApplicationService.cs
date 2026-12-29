using DMIProxy.Contract;

namespace DMIProxy.ApplicationService;

public interface IMetObsApplicationService
{
    Task<RainDTO> GetRain(string stationId);
}
