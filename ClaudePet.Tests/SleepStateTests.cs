using ClaudePet;

namespace ClaudePet.Tests;

public class SleepStateTests
{
    [Fact]
    public void AllZeroIsNeverSleep()
    {
        var s = new PetActions.SleepState(0, 0, 0, 0);
        Assert.True(s.IsNeverSleep);
        Assert.True(s.AnyNever);
        Assert.Equal("Plugged in: lid does nothing, sleep never\nBattery: lid does nothing, sleep never", s.ToString());
    }

    [Fact]
    public void NormalSleepIsNeitherOnNorStuck()
    {
        var s = new PetActions.SleepState(1, 1, 1800, 900);
        Assert.False(s.IsNeverSleep);
        Assert.False(s.AnyNever);
        Assert.Equal("Plugged in: lid sleeps, sleep after 30 min\nBattery: lid sleeps, sleep after 15 min", s.ToString());
    }

    // The bug that shipped: lid sleeps but idle sleep was left on "never" by another app.
    // Not fully "on", yet "stop never sleep" must still fix it.
    [Fact]
    public void HalfNeverIsNotOnButStopStillApplies()
    {
        var s = new PetActions.SleepState(1, 1, 0, 0);
        Assert.False(s.IsNeverSleep);
        Assert.True(s.AnyNever);
    }
}
