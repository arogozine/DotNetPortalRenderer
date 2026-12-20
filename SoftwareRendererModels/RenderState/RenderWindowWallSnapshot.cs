using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Id = {Id}, XLeft = {XLeft}, XRight = {XRight}")]
public sealed class RenderWindowWallSnapshot : RenderWindowSnapshot
{
    public int Id => Wall.Id;
    public int Offset { get; set; }
    public RenderableWall Wall { get; set; } = null!;
}
