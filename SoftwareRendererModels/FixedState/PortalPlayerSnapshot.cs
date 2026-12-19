using System.Diagnostics;

namespace SoftwareRendererModels;

[DebuggerDisplay("Sector = {Sector}, X = {X}, Y = {Y}")]
public sealed class PortalPlayerSnapshot : IFixedState
{
    public int Sector { get; set; }
    public float Angle { get; set; }
    public float Sin { get; set; }
    public float Cos { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public XyzTuple Velocity { get; set; }
    public float Yaw { get; set; }

    // AI Assisted: drives sprite animation frames
    public float AnimationSeconds { get; set; }

    // AI Assisted
    public void CopyTo(PortalPlayerSnapshot target)
    {
        target.Sector = Sector;
        target.Angle = Angle;
        target.Sin = Sin;
        target.Cos = Cos;
        target.X = X;
        target.Y = Y;
        target.Z = Z;
        target.Velocity = Velocity;
        target.Yaw = Yaw;
        target.AnimationSeconds = AnimationSeconds;
    }
}
