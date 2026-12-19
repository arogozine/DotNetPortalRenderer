using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("XLeft = {XLeft}, XRight = {XRight}, Depth = {Depth}")]
public abstract class RenderWindowSnapshot
{
    public int XLeft { get; set; }
    public int XRight { get; set; }
    public int Depth { get; set; }
}