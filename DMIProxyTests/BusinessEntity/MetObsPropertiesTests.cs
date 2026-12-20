using DMIProxy.BusinessEntity.MetObs;

namespace DMIProxyTests.BusinessEntity;

[TestClass]
public class MetObsPropertiesTests
{
    [TestMethod]
    public void Rain1h_WhenParameterIsPrecipitation_ReturnsValue()
    {
        var properties = new Properties
        {
            ParameterId = "precip_past1h",
            Value = 2.75
        };

        Assert.AreEqual(2.75, properties.Rain1h());
    }

    [TestMethod]
    public void Rain1h_WhenParameterIsNotPrecipitation_ThrowsInvalidOperationException()
    {
        var properties = new Properties
        {
            ParameterId = "air_temp",
            Value = 2.75
        };

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => properties.Rain1h());

        Assert.AreEqual("Not a rain measurement", exception.Message);
    }
}
