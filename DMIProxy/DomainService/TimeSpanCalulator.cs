using DMIProxy.BusinessEntity;
using System.Collections.ObjectModel;

namespace DMIProxy.DomainService;

public class TimeSpanCalculator(IDateTimeProvider dateTimeProvider) : ITimeSpanCalculator
{
    /// <summary>
    /// Calculate the time to the top of the hour (+ 5 min)
    /// </summary>
    /// <param name="hours">the number of hour to skip</param>
    /// <returns></returns>
    public TimeSpan AtTheTopOfTheHour(int hours)
    {
        var now = dateTimeProvider.Now;
        var minutesToTopOfTheHour = 5 + 60 - now.Minute;
        var minutesToExpire = ((hours - 1) * 60) + minutesToTopOfTheHour;
        return TimeSpan.FromMinutes(minutesToExpire);
    }

    /// <summary>
    /// Calculate the timespan to the next time of the day when the time is equal to the given hour and minute ether AM or PM
    /// </summary>
    /// <param name="updateTime">A list of hour and minutes when it is time to update</param>
    /// <returns></returns>
    public TimeSpan FixTime(Collection<TimeOnly> updateTime)
    {
        ArgumentNullException.ThrowIfNull(updateTime);

        var now = dateTimeProvider.Now;
        var expirationTime = NextExpirationTime(now, updateTime);

        return expirationTime - now;
    }

    private static DateTime NextExpirationTime(DateTime now, Collection<TimeOnly> updateTime)
    {
        var today = DateOnly.FromDateTime(now);
        foreach (var t in updateTime)
        {
            var expirationTime = new DateTime(today.Year, today.Month, today.Day, t.Hour, t.Minute, 0, DateTimeKind.Local);
            if (expirationTime > now)
            {
                return expirationTime;
            }
        }

        // If no time is found, return the first time in the list
        today = today.AddDays(1);
        var time = updateTime[0];
        return new DateTime(today.Year, today.Month, today.Day, time.Hour, time.Minute, 0, DateTimeKind.Local);
    }
}
