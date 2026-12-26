namespace RenderingEngine.Snapshot;

/// <summary>
/// where the player is and looks, for one frame.
/// AI Assisted
/// </summary>
[DebuggerDisplay("Sector = {Sector}, X = {X}, Y = {Y}")]
internal readonly record struct Eye
{
    public int Sector { get; init; }
    public float Angle { get; init; }
    public float Sin { get; init; }
    public float Cos { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
    public float Z { get; init; }
    public float Yaw { get; init; }
}
