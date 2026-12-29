using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace DMIProxy.BusinessEntity.MetObs;

public class DmiMetObsData
{
    [JsonPropertyName("type")]
    public string Type { get; init; }

    [JsonPropertyName("features")]
    public Collection<Feature> Features { get; init; }

    [JsonPropertyName("timeStamp")]
    public DateTime TimeStamp { get; init; }

    [JsonPropertyName("numberReturned")]
    public int NumberReturned { get; init; }

    [JsonPropertyName("links")]
    public Collection<Link> Links { get; init; }

    public double Rain1h()
    {
        var thisHour = Features.FirstOrDefault(f => f.ThisHour());
        return thisHour == null ? 0.0 : thisHour.Rain1h();
    }

    public double RainToday()
    {
        var rainToday = Features.Where(f => f.ThisDay()).Sum(f => f.Rain1h());
        return rainToday;
    }

    public double RainThisMonth()
    {
        var rainThisMonth = Features.Where(f => f.ThisMonth()).Sum(f => f.Rain1h());
        return Math.Round(rainThisMonth, 2);
    }

    public bool AllRecived()
    {
        return Features.Count == NumberReturned;
    }
}
