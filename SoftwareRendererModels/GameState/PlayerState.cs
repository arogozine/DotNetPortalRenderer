using System.Diagnostics;

namespace SoftwareRendererModels.GameState;

[DebuggerDisplay("Sector = {Sector}")]
public class PlayerState
{
    public XyzTuple Where { get; set; }
    public XyzTuple Velocity { get; set; }
    public float Angle { get; set; }
    public float Yaw { get; set; }
    public int Sector { get; set; }
    public int? Sprite { get; set; }
}