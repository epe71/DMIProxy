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
        var expectedRainDTO = new RainDto
        {
            Rain1h = 0.5,
            RainToday = 5.2,
            RainThisMonth = 42.0,
            TimeStamp = DateTime.UtcNow,
            NumberReturned = 1
        };

        var metObsServiceMock = new Mock<IMetObsApplicationService>();
        _ = metObsServiceMock
            .Setup(s => s.GetRain(It.IsAny<string>()))
            .ReturnsAsync(expectedRainDTO);

        var controller = new MetObsController(metObsServiceMock.Object);

        // Act
        var result = await controller.GetRain("06072");

        // Assert
        _ = Assert.IsInstanceOfType<JsonResult>(result);
        var jsonResult = result as JsonResult;
        Assert.IsNotNull(jsonResult);

        var actualRainDTO = jsonResult.Value as RainDto;
        Assert.IsNotNull(actualRainDTO);
        Assert.AreEqual(expectedRainDTO.Rain1h, actualRainDTO.Rain1h);
        Assert.AreEqual(expectedRainDTO.RainToday, actualRainDTO.RainToday);
        Assert.AreEqual(expectedRainDTO.RainThisMonth, actualRainDTO.RainThisMonth);
        Assert.AreEqual(expectedRainDTO.NumberReturned, actualRainDTO.NumberReturned);
        Assert.AreEqual(expectedRainDTO.TimeStamp, actualRainDTO.TimeStamp);
    }
}
