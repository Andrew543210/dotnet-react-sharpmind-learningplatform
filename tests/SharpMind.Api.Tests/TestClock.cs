namespace SharpMind.Api.Tests;

// Follows the real clock and can be moved forward, so time limits are tested without waiting for them.
public sealed class TestClock : TimeProvider
{
    private TimeSpan offset;
    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + offset;
    public void Advance(TimeSpan by) => offset += by;
}
