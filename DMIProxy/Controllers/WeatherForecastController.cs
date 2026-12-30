using DMIProxy.ApplicationService;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace DMIProxy.Controllers;

/// <summary>
/// Controller for retrieving weather forecasts.
/// </summary>
[ApiController]
[Route("MetObs")]
public class WeatherForecastController(IWeatherForecastService weatherForecastService) : ControllerBase
{
    /// <summary>
    /// Get the current weather forecast for a station e.g. Aarhus
    /// </summary>
    /// <param name="stationId" example="2624652">The station id to get the weather forecast for</param>
    /// <returns>An <see cref="IActionResult"/> with a Danish text weather forecast for today.</returns>
    [HttpGet("WeatherForecast/{stationId}")]
    public async Task<IActionResult> GetWeatherForecast([RegularExpression(@"^\d{7}$")] string stationId)
    {
        var forecastDTO = await weatherForecastService.GetWeatherForecast(stationId);
        return new JsonResult(forecastDTO);
    }
}
