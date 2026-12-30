using DMIProxy.ApplicationService;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace DMIProxy.Controllers;

/// <summary>
/// Controller for retrieving meteorological rain measurements.
/// </summary>
[ApiController]
[Route("MetObs")]
public class MetObsController(IMetObsApplicationService metObsApplicationService) : ControllerBase
{
    /// <summary>
    /// Get rain measurement from the last hour, day and month for a given [stationId](https://www.dmi.dk/friedata/dokumentation/data/meteorological-observation-data-stations)
    /// from DMI Open Data service via Meteorological Observation API.
    /// </summary>
    /// <param name="stationId" example="06072">
    /// id of the station to get information for.
    /// </param>
    /// <returns>
    /// An <see cref="IActionResult"/> containing rain statistics (1 hour, day, month) in JSON format.
    /// </returns>
    [HttpGet("Rain/{stationId}/")]
    public async Task<IActionResult> GetRain([RegularExpression(@"^\d{5}$")] string stationId)
    {
        var statisticsDTO = await metObsApplicationService.GetRain(stationId);
        return new JsonResult(statisticsDTO);
    }
}
