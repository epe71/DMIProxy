using DMIProxy.DomainService;

namespace DMIProxyTests.DomainService;

[TestClass]
public class SimpleMovingAverageTests
{
    [TestMethod]
    public void Constructor_NonPositiveWindow_ThrowsArgumentOutOfRangeException()
    {
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SimpleMovingAverage(0));
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SimpleMovingAverage(-1));
    }

    [TestMethod]
    public void Update_ReturnsAverageOfCurrentWindowAndEvictsOldValues()
    {
        var calculator = new SimpleMovingAverage(3);

        Assert.AreEqual(2.0 / 3.0, calculator.Update(2), 0.0001);
        Assert.AreEqual(2.0, calculator.Update(4), 0.0001);
        Assert.AreEqual(4.0, calculator.Update(6), 0.0001);
        Assert.AreEqual(6.0, calculator.Update(8), 0.0001);
        Assert.AreEqual(8.0, calculator.Update(10), 0.0001);
    }
}
