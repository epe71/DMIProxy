using DMIProxy.DomainService;
using DMIProxyTests.Builder;
using System.Collections.ObjectModel;

namespace DMIProxyTests.DomainService;

[TestClass]
public class TimeSpanCalculatorTests
{
    [TestMethod]
    [DataRow(0, 5)]
    [DataRow(6, 10)]
    [DataRow(12, 4)]
    [DataRow(18, 11)]
    public void TimespanToFixTime(int hour, int hourSpan)
    {
        // Arrange
        var mockDateTime = new MockDateTimeProviderBuilder()
            .WithDateTime(new DateTime(2025, 3, 30, hour, 1, 20, DateTimeKind.Local))
            .Build();

        var timeSpanCalculator = new TimeSpanCalculator(mockDateTime);

        // Act
        var updateTime = new Collection<TimeOnly>()
        {
            new(6, 0),
            new(17, 0)
        };
        var result = timeSpanCalculator.FixTime(updateTime);
        Console.WriteLine(mockDateTime.Now);
        Console.WriteLine(result);
        Console.WriteLine(mockDateTime.Now + result);

        // Assert
        Assert.AreEqual(hourSpan, result.Hours);
        Assert.AreEqual(58, result.Minutes);
        Assert.AreEqual(40, result.Seconds);
    }

    [TestMethod]
    [DataRow(0, 3, 4, 2)]
    [DataRow(0, 33, 3, 32)]
    public void AtTheTopOfThehour(int hour, int minutes, int spanHour, int spanMinute)
    {
        // Arrange
        var mockDateTime = new MockDateTimeProviderBuilder()
            .WithDateTime(new DateTime(2025, 3, 30, hour, minutes, 20, DateTimeKind.Local))
            .Build();
        var timeSpanCalculator = new TimeSpanCalculator(mockDateTime);

        // Act
        var result = timeSpanCalculator.AtTheTopOfTheHour(4);

        // Assert
        Assert.AreEqual(spanHour, result.Hours);
        Assert.AreEqual(spanMinute, result.Minutes);
        Assert.AreEqual(0, result.Seconds);
    }

    [TestMethod]
    public void FixTime_AtConfiguredTime_ExpiresAtThatTimeTomorrow()
    {
        var dateTimeProvider = new MockDateTimeProviderBuilder()
            .WithDateTime(new DateTime(2025, 3, 30, 12, 0, 0, DateTimeKind.Local))
            .Build();
        var calculator = new TimeSpanCalculator(dateTimeProvider);

        var result = calculator.FixTime([new TimeOnly(12, 0)]);

        Assert.AreEqual(TimeSpan.FromDays(1), result);
    }

    [TestMethod]
    public void FixTime_NullUpdateTimes_ThrowsArgumentNullException()
    {
        var dateTimeProvider = new MockDateTimeProviderBuilder().Build();
        var calculator = new TimeSpanCalculator(dateTimeProvider);

        _ = Assert.ThrowsExactly<ArgumentNullException>(() => calculator.FixTime(null!));
    }

    [TestMethod]
    public void FixTime_EmptyUpdateTimes_ThrowsInvalidOperationException()
    {
        var dateTimeProvider = new MockDateTimeProviderBuilder().Build();
        var calculator = new TimeSpanCalculator(dateTimeProvider);

        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => calculator.FixTime([]));
    }
}
