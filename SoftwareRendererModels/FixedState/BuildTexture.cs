namespace SoftwareRendererModels.FixedState;

public sealed class BuildTexture : GameTexture
{
    public byte[] Lookup { get; }
    public PaletteTable Palettes { get; }

    public BuildTexture(string name, int width, int height, byte[] lookup, PaletteTable palettes) : base(name, width, height)
    {
        Lookup = lookup;
        Palettes = palettes;
    }
}
