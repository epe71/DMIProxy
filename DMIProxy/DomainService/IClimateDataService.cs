using DMIProxy.BusinessEntity.MetObs;

namespace DMIProxy.DomainService;

public interface IClimateDataService
{
    enum ParameterId
    {
        acc_heating_degree_days_17,
        mean_temp
    }

    Task<DmiMetObsData> GetParameterId(ParameterId parameterId, int limit);
}