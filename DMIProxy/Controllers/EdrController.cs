using DMIProxy.ApplicationService;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace DMIProxy.Controllers;

/// <summary>
/// Controller for retrieving forecasts through the DMI EDR API.
/// </summary>
[ApiController]
[Route("MetObs")]
public class EdrController(IEdrApplicationService edrApplicationService) : ControllerBase
{
    /// <summary>
    /// Get forecast from DMI Open Data service via EDR api
    /// </summary>
    /// <param name="forecastParameter" example="total-precipitation">
    /// The parameter to get the forecast for. It is hardcoded for the harmonie_dini_sf model and the city of Aarhus.
    /// </param>
    /// <returns>An <see cref="IActionResult"/> containing the forecast data in Home Assistant format.</returns>
    [HttpGet("EDR/{forecastParameter}")]
    public async Task<IActionResult> GetEdrForecast([RegularExpression(@"^[a-z0-9-]+$")] string forecastParameter)
    {
        var forecastDTO = await edrApplicationService.GetEdrForecast(forecastParameter);
        return new JsonResult(forecastDTO);
    }
}
