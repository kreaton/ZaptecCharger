using Zaptec.Api;

namespace ZaptecMonitor.Tests;

public class ChargeScheduleTests
{
    private static readonly ChargeSchedule Night = new(new(23, 0), new(6, 0));
    private static DateTime At(int hour, int minute = 0) => new(2026, 1, 5, hour, minute, 0);

    private static readonly ChargerState Charging = new() { Mode = ChargerOperationMode.ConnectedCharging };
    private static readonly ChargerState Paused = new() { Mode = ChargerOperationMode.ConnectedFinished, FinalStopActive = true };
    private static readonly ChargerState Finished = new() { Mode = ChargerOperationMode.ConnectedFinished };
    private static readonly ChargerState NoCar = new() { Mode = ChargerOperationMode.Disconnected, FinalStopActive = true };

    [Theory]
    [InlineData(22, 59, false)]
    [InlineData(23, 0, true)]
    [InlineData(2, 0, true)]
    [InlineData(5, 59, true)]
    [InlineData(6, 0, false)]
    public void A_window_can_go_past_midnight(int hour, int minute, bool allowed) =>
        Assert.Equal(allowed, Night.IsAllowed(At(hour, minute)));

    [Fact]
    public void A_window_can_be_within_a_day_or_all_day()
    {
        var day = new ChargeSchedule(new(10, 0), new(14, 0));
        Assert.True(day.IsAllowed(At(10)));
        Assert.False(day.IsAllowed(At(14)));
        Assert.True(new ChargeSchedule(new(8, 0), new(8, 0)).IsAllowed(At(3)));
    }

    [Fact]
    public void The_schedule_starts_a_paused_car_inside_the_window_and_pauses_it_outside()
    {
        Assert.Equal(ScheduleAction.Start, Night.Decide(Paused, At(23)));
        Assert.Equal(ScheduleAction.Stop, Night.Decide(Charging, At(6)));
        Assert.Equal(ScheduleAction.None, Night.Decide(Charging, At(23)));
        Assert.Equal(ScheduleAction.None, Night.Decide(Paused, At(6)));
    }

    [Fact]
    public void The_schedule_leaves_a_full_or_missing_car_alone()
    {
        Assert.Equal(ScheduleAction.None, Night.Decide(Finished, At(23)));
        Assert.Equal(ScheduleAction.None, Night.Decide(NoCar, At(23)));
    }

    [Fact]
    public void Each_edge_can_be_switched_off()
    {
        Assert.Equal(ScheduleAction.None, (Night with { StartAtFrom = false }).Decide(Paused, At(23)));
        Assert.Equal(ScheduleAction.None, (Night with { PauseAtTo = false }).Decide(Charging, At(12)));
    }

    [Theory]
    [InlineData(12, 5, 23)]
    [InlineData(23, 6, 6)]
    [InlineData(3, 5, 6)]
    public void The_next_change_is_the_nearest_edge(int hour, int day, int expected) =>
        Assert.Equal(new DateTime(2026, 1, day, expected, 0, 0), Night.NextBoundary(At(hour)));

    [Theory]
    [InlineData("7:05", true)]
    [InlineData(" 07.05 ", true)]
    [InlineData("0705", true)]
    [InlineData("25:00", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Times_can_be_typed_in_several_ways(string? text, bool valid)
    {
        Assert.Equal(valid, ChargeSchedule.TryParseTime(text, out var time));
        if (valid) Assert.Equal(new TimeOnly(7, 5), time);
    }

    [Fact]
    public void There_is_only_a_schedule_when_the_settings_make_sense()
    {
        Assert.NotNull(ChargeSchedule.FromSettings(new() { Enabled = true }));
        Assert.Null(ChargeSchedule.FromSettings(new() { Enabled = false }));
        Assert.Null(ChargeSchedule.FromSettings(new() { Enabled = true, From = "soon" }));
        Assert.Null(ChargeSchedule.FromSettings(new() { Enabled = true, StartAtFrom = false, PauseAtTo = false }));
    }
}
