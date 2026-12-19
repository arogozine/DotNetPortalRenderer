using System.Diagnostics;

namespace SoftwareRendererModels;

[DebuggerDisplay("XLeft = {XLeft}, XRight = {XRight}, Depth = {Depth}")]
public abstract class RenderWindowSnapshot : IRenderState
{
    public int XLeft { get; set; }
    public int XRight { get; set; }
    public int Depth { get; set; }
}