using DMIProxy.ApplicationService;
using DMIProxy.Contract;
using DMIProxy.Controllers;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace DMIProxyTests.Controllers;

[TestClass]
public class MetObsControllerTests
{
    [TestMethod]
    public async Task GetRain_ReturnsExpectedRainDTO()
    {
        // Arrange
        var expectedRainDTO = new RainDTO
        {
            Rain1h = 0.5,
            RainToday = 5.2,
            RainThisMonth = 42.0,
            TimeStamp = DateTime.UtcNow,
            NumberReturned = 1
        };

        var metObsServiceMock = new Mock<IMetObsApplicationService>();
        metObsServiceMock
            .Setup(s => s.GetRain(It.IsAny<string>()))
            .ReturnsAsync(expectedRainDTO);

        var edrServiceMock = new Mock<IEdrApplicationService>();
        var weatherForecastServiceMock = new Mock<IWeatherForecastService>();
        var climateDataApplicationService = new Mock<IClimateDataApplicationService>();

        var controller = new MetObsController(
            metObsServiceMock.Object,
            edrServiceMock.Object,
            weatherForecastServiceMock.Object,
            climateDataApplicationService.Object);

        // Act
        var result = await controller.GetRain("06072");

        // Assert
        Assert.IsInstanceOfType<JsonResult>(result);
        var jsonResult = result as JsonResult;
        Assert.IsNotNull(jsonResult);

        var actualRainDTO = jsonResult.Value as RainDTO;
        Assert.IsNotNull(actualRainDTO);
        Assert.AreEqual(expectedRainDTO.Rain1h, actualRainDTO.Rain1h);
        Assert.AreEqual(expectedRainDTO.RainToday, actualRainDTO.RainToday);
        Assert.AreEqual(expectedRainDTO.RainThisMonth, actualRainDTO.RainThisMonth);
        Assert.AreEqual(expectedRainDTO.NumberReturned, actualRainDTO.NumberReturned);
        Assert.AreEqual(expectedRainDTO.TimeStamp, actualRainDTO.TimeStamp);
    }


    [TestMethod]
    public async Task GetEdrForecast_ReturnsExpectedForecastDTO()
    {
        // Arrange
        var expectedForecastDTO = new HomeAssistantDTO
        {
            Data =
            [
                new() { Date = "2025-05-24 17:17:45", Value = 20.5 },
            ],
            Description = "Test forecast description"
        };

        var edrServiceMock = new Mock<IEdrApplicationService>();
        edrServiceMock
            .Setup(s => s.GetEdrForecast(It.IsAny<string>()))
            .ReturnsAsync(expectedForecastDTO);

        var metObsServiceMock = new Mock<IMetObsApplicationService>();
        var weatherForecastServiceMock = new Mock<IWeatherForecastService>();
        var climateDataApplicationService = new Mock<IClimateDataApplicationService>();

        var controller = new MetObsController(
            metObsServiceMock.Object,
            edrServiceMock.Object,
            weatherForecastServiceMock.Object,
            climateDataApplicationService.Object);

        // Act
        var result = await controller.GetEdrForecast("sampleParameter");

        // Assert
        Assert.IsInstanceOfType<JsonResult>(result);
        var jsonResult = result as JsonResult;
        Assert.IsNotNull(jsonResult);
        var actualForecastDTO = jsonResult.Value as HomeAssistantDTO;
        Assert.IsNotNull(actualForecastDTO);
        Assert.AreEqual(expectedForecastDTO.Description, actualForecastDTO.Description);
        Assert.HasCount(expectedForecastDTO.Data.Count, actualForecastDTO.Data);
    }


    [TestMethod]
    public async Task GetWeatherForecast_ReturnsExpectedForecast()
    {
        // Arrange
        var expectedForecast = new ForecastMessageDTO
        {
            Time = DateTime.UtcNow,
            Headline = "Sunny",
            Message = "Clear skies and warm temperatures."
        };

        var weatherForecastServiceMock = new Mock<IWeatherForecastService>();
        weatherForecastServiceMock
            .Setup(s => s.GetWeatherForecast(It.IsAny<string>()))
            .ReturnsAsync(expectedForecast);

        var metObsServiceMock = new Mock<IMetObsApplicationService>();
        var edrServiceMock = new Mock<IEdrApplicationService>();
        var climateDataApplicationService = new Mock<IClimateDataApplicationService>();

        var controller = new MetObsController(
            metObsServiceMock.Object,
            edrServiceMock.Object,
            weatherForecastServiceMock.Object,
            climateDataApplicationService.Object);

        // Act
        var result = await controller.GetWeatherForecast("station123");

        // Assert
        Assert.IsInstanceOfType<JsonResult>(result);
        var jsonResult = result as JsonResult;
        Assert.IsNotNull(jsonResult);
        var forecast = jsonResult.Value as ForecastMessageDTO;
        Assert.IsNotNull(forecast);
        Assert.AreEqual(expectedForecast.Headline, forecast.Headline);
        Assert.AreEqual(expectedForecast.Message, forecast.Message);
        Assert.AreEqual(expectedForecast.Time, forecast.Time);
    }

    [TestMethod]
    public async Task GetHeatingDegreeDays_ReturnsExpectedDTO()
    {
        var expected = new HomeAssistantDTO
        {
            Name = "Heating degree days",
            Description = "Current year",
            Data = []
        };
        var climateDataService = new Mock<IClimateDataApplicationService>();
        climateDataService
            .Setup(service => service.GetHeatingDegreeDays())
            .ReturnsAsync(expected);
        var controller = CreateController(climateDataService: climateDataService.Object);

        var result = await controller.GetHeatingDegreeDays();

        var jsonResult = Assert.IsInstanceOfType<JsonResult>(result);
        Assert.AreSame(expected, jsonResult.Value);
        climateDataService.Verify(service => service.GetHeatingDegreeDays(), Times.Once);
    }

    [TestMethod]
    public async Task GetAverageHeatingDegreeDays_PassesYearCountAndReturnsExpectedDTO()
    {
        const int numberOfYears = 10;
        var expected = new HomeAssistantDTO
        {
            Name = "Average heating degree days",
            Description = "10 year average",
            Data = []
        };
        var climateDataService = new Mock<IClimateDataApplicationService>();
        climateDataService
            .Setup(service => service.GetAverageHeatingDegreeDays(numberOfYears))
            .ReturnsAsync(expected);
        var controller = CreateController(climateDataService: climateDataService.Object);

        var result = await controller.GetAverageHeatingDegreeDays(numberOfYears);

        var jsonResult = Assert.IsInstanceOfType<JsonResult>(result);
        Assert.AreSame(expected, jsonResult.Value);
        climateDataService.Verify(service => service.GetAverageHeatingDegreeDays(numberOfYears), Times.Once);
    }

    private static MetObsController CreateController(IClimateDataApplicationService? climateDataService = null)
    {
        return new MetObsController(
            Mock.Of<IMetObsApplicationService>(),
            Mock.Of<IEdrApplicationService>(),
            Mock.Of<IWeatherForecastService>(),
            climateDataService ?? Mock.Of<IClimateDataApplicationService>());
    }
}
