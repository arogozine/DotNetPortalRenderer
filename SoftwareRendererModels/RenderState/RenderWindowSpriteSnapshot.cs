using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

/// <summary>
/// Render Window Snapshot for a certain depth. For sprite rendering.
/// </summary>
[DebuggerDisplay("XLeft = {XLeft}, XRight = {XRight}, Depth = {Depth}, RenderDepth = {RenderDepth}")]
public sealed class RenderWindowSpriteSnapshot : RenderWindowSnapshot
{
    public int RenderDepth { get; set; }
}
