using DMIProxy.ApplicationService;
using DMIProxy.Contract;
using DMIProxy.Controllers;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace DMIProxyTests.Controllers;

[TestClass]
public class ClimateDataControllerTests
{
    [TestMethod]
    public async Task GetHeatingDegreeDays_ReturnsExpectedDTO()
    {
        var expected = new HomeAssistantDto
        {
            Name = "Heating degree days",
            Description = "Current year",
            Data = []
        };
        var climateDataService = new Mock<IClimateDataApplicationService>();
        _ = climateDataService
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
        var expected = new HomeAssistantDto
        {
            Name = "Average heating degree days",
            Description = "10 year average",
            Data = []
        };
        var climateDataService = new Mock<IClimateDataApplicationService>();
        _ = climateDataService
            .Setup(service => service.GetAverageHeatingDegreeDays(numberOfYears))
            .ReturnsAsync(expected);
        var controller = CreateController(climateDataService: climateDataService.Object);

        var result = await controller.GetAverageHeatingDegreeDays(numberOfYears);

        var jsonResult = Assert.IsInstanceOfType<JsonResult>(result);
        Assert.AreSame(expected, jsonResult.Value);
        climateDataService.Verify(service => service.GetAverageHeatingDegreeDays(numberOfYears), Times.Once);
    }

    private static ClimateDataController CreateController(IClimateDataApplicationService? climateDataService = null) =>
        new(climateDataService ?? Mock.Of<IClimateDataApplicationService>());
}
