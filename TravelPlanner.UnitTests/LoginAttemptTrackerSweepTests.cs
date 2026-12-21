using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class LoginAttemptTrackerSweepTests
{
    private sealed class ManualTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    [Fact]
    public void TryReserveAttempt_WhenASweepRunsBeforeTheWindowEnds_KeepsTheBlockedEntry()
    {
        const string blocked = "a@example.com|127.0.0.1";
        var time = new ManualTime();
        var tracker = new LoginAttemptTracker(time);
        for (var i = 0; i < LoginAttemptTracker.MaxAttempts; i++)
        {
            Assert.True(tracker.TryReserveAttempt(blocked));
        }

        // Longer than the sweep interval (1 min) but shorter than the window (10 min).
        time.Advance(TimeSpan.FromMinutes(2));
        Assert.True(tracker.TryReserveAttempt("b@example.com|127.0.0.1")); // runs a sweep

        Assert.False(tracker.TryReserveAttempt(blocked));
    }
}