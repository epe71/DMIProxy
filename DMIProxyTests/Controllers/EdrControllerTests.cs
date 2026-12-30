using DMIProxy.ApplicationService;
using DMIProxy.Contract;
using DMIProxy.Controllers;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace DMIProxyTests.Controllers;

[TestClass]
public class EdrControllerTests
{
    [TestMethod]
    public async Task GetEdrForecast_ReturnsExpectedForecastDTO()
    {
        // Arrange
        var expectedForecastDTO = new HomeAssistantDto
        {
            Data =
            [
                new() { Date = "2025-05-24 17:17:45", Value = 20.5 },
            ],
            Description = "Test forecast description"
        };

        var edrServiceMock = new Mock<IEdrApplicationService>();
        _ = edrServiceMock
            .Setup(s => s.GetEdrForecast(It.IsAny<string>()))
            .ReturnsAsync(expectedForecastDTO);

        var controller = new EdrController(edrServiceMock.Object);

        // Act
        var result = await controller.GetEdrForecast("sampleParameter");

        // Assert
        _ = Assert.IsInstanceOfType<JsonResult>(result);
        var jsonResult = result as JsonResult;
        Assert.IsNotNull(jsonResult);
        var actualForecastDTO = jsonResult.Value as HomeAssistantDto;
        Assert.IsNotNull(actualForecastDTO);
        Assert.AreEqual(expectedForecastDTO.Description, actualForecastDTO.Description);
        Assert.HasCount(expectedForecastDTO.Data.Count, actualForecastDTO.Data);
    }
}
