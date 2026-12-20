using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("XLeft = {XLeft}, XRight = {XRight}, Depth = {Depth}, RenderDepth = {RenderDepth}")]
public sealed class RenderWindowSpriteSnapshot : RenderWindowSnapshot
{
    public int RenderDepth { get; set; }
}
