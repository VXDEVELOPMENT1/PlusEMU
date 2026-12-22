namespace Plus.Tests;

/// <summary>A clock that moves on at every reading, so the Wired save limit never refuses a save.</summary>
internal sealed class EverySaveInItsOwnSlot : TimeProvider
{
    private long _seconds;

    public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Interlocked.Increment(ref _seconds));
}
