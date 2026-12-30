using DMIProxy.ApplicationService;
using DMIProxy.Contract;
using DMIProxy.Controllers;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace DMIProxyTests.Controllers;

[TestClass]
public class WeatherForecastControllerTests
{
    [TestMethod]
    public async Task GetWeatherForecast_ReturnsExpectedForecast()
    {
        // Arrange
        var expectedForecast = new ForecastMessageDto
        {
            Time = DateTime.UtcNow,
            Headline = "Sunny",
            Message = "Clear skies and warm temperatures."
        };

        var weatherForecastServiceMock = new Mock<IWeatherForecastService>();
        _ = weatherForecastServiceMock
            .Setup(s => s.GetWeatherForecast(It.IsAny<string>()))
            .ReturnsAsync(expectedForecast);

        var controller = new WeatherForecastController(weatherForecastServiceMock.Object);

        // Act
        var result = await controller.GetWeatherForecast("station123");

        // Assert
        _ = Assert.IsInstanceOfType<JsonResult>(result);
        var jsonResult = result as JsonResult;
        Assert.IsNotNull(jsonResult);
        var forecast = jsonResult.Value as ForecastMessageDto;
        Assert.IsNotNull(forecast);
        Assert.AreEqual(expectedForecast.Headline, forecast.Headline);
        Assert.AreEqual(expectedForecast.Message, forecast.Message);
        Assert.AreEqual(expectedForecast.Time, forecast.Time);
    }
}
