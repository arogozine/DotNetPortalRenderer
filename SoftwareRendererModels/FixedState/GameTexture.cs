using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Name = {Name}, {Width}x{Height}")]
public abstract class GameTexture : IUniqueName
{
    public string Name { get; }
    public int Width { get; }
    public int Height { get; }
    public short LeftOffset { get; init; }
    public short TopOffset { get; init; }

    protected GameTexture(string name, int width, int height)
    {
        Name = name;
        Width = width;
        Height = height;
    }
}