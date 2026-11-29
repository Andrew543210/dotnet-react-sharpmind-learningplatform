namespace SharpMind.Api.Infrastructure;

public static class Clock
{
    // Read from the registered clock, so time limits can be tested without waiting.
    public static DateTime UtcNow(this TimeProvider clock) => clock.GetUtcNow().UtcDateTime;
}
