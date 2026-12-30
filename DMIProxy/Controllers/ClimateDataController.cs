using DMIProxy.ApplicationService;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace DMIProxy.Controllers;

/// <summary>
/// Controller for retrieving climate data.
/// </summary>
[ApiController]
[Route("MetObs")]
public class ClimateDataController(IClimateDataApplicationService climateDataApplicationService) : ControllerBase
{
    /// <summary>
    /// Retrieves the heating degree days data for Denmark.
    /// </summary>
    /// <returns>
    /// An <see cref="IActionResult"/> containing the heating degree days data in JSON format.
    /// </returns>
    [HttpGet("ClimateData/HeatingDegreeDays")]
    public async Task<IActionResult> GetHeatingDegreeDays()
    {
        var heatingDegreeDaysDTO = await climateDataApplicationService.GetHeatingDegreeDays();
        return new JsonResult(heatingDegreeDaysDTO);
    }

    /// <summary>
    /// Retrieves the average heating degree days data for Denmark.
    /// </summary>
    /// <param name="numberOfYears" example="10">
    /// The number of years to use in average. Must be between 1 and 20 (inclusive)
    /// </param>
    /// <returns>
    /// An <see cref="IActionResult"/> containing the heating degree days data in JSON format.
    /// </returns>
    [HttpGet("ClimateData/AverageHeatingDegreeDays/{numberOfYears:int}")]
    public async Task<IActionResult> GetAverageHeatingDegreeDays([FromRoute][Range(1, 20)] int numberOfYears)
    {
        var heatingDegreeDaysDTO = await climateDataApplicationService.GetAverageHeatingDegreeDays(numberOfYears);
        return new JsonResult(heatingDegreeDaysDTO);
    }
}
