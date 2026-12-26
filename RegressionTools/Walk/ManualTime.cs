namespace RegressionTools;

/// <summary>
/// a clock that only moves when told to, so that animations are the same on every run.
/// AI Assisted.
/// </summary>
internal sealed class ManualTime : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public void Advance(TimeSpan time) => _ticks += time.Ticks;
}
