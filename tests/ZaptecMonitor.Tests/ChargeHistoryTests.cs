using Zaptec.Api;

namespace ZaptecMonitor.Tests;

public class ChargeHistoryTests
{
    private static DateTimeOffset At(int hour, int minute = 0) => new(2026, 1, 5, hour, minute, 0, TimeSpan.Zero);

    private static (int Hour, double Kwh, bool Estimated)[] Hourly(ChargeSession session, TimeZoneInfo? zone = null) =>
        ChargeHistory.ToHourly([session], zone ?? TimeZoneInfo.Utc)
            .Select(h => (h.HourStart.Hour, Math.Round(h.Kwh, 3), h.Estimated)).ToArray();

    [Fact]
    public void Readings_go_to_the_hour_before_them() =>
        Assert.Equal([(10, 3, false), (11, 7, false)], Hourly(new()
            { Start = At(10, 30), End = At(12), EnergyKwh = 10, Readings = [new(At(11), 3), new(At(12), 7)] }));

    [Fact]
    public void Cumulative_readings_give_the_same_total() =>
        Assert.Equal([(10, 3, false), (11, 7, false), (12, 1, false)], Hourly(new()
            { Start = At(10), End = At(13), EnergyKwh = 11, Readings = [new(At(11), 3), new(At(12), 10), new(At(13), 11)] }));

    [Fact]
    public void Energy_after_an_idle_time_belongs_to_the_last_hour() =>
        Assert.Equal([(4, 5, false)], Hourly(new()
            { Start = At(1), End = At(5), EnergyKwh = 5, Readings = [new(At(5), 5)] }));

    [Fact]
    public void A_session_without_readings_is_spread_evenly_and_marked() =>
        Assert.Equal([(10, 1, true), (11, 2, true), (12, 1, true)], Hourly(new()
            { Start = At(10, 30), End = At(12, 30), EnergyKwh = 4 }));

    [Fact]
    public void Hours_are_in_the_given_time_zone() =>
        Assert.Equal([(11, 2, true)], Hourly(new() { Start = At(10), End = At(11), EnergyKwh = 2 },
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen")));

    [Fact]
    public void Sessions_without_an_end_or_energy_are_handled()
    {
        Assert.Equal([(10, 2, true)], Hourly(new() { Start = At(10), EnergyKwh = 2 }));
        Assert.Empty(Hourly(new() { Start = At(10), End = At(12) }));
    }
}
