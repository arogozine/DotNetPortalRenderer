using System.Diagnostics;

namespace SoftwareRendererModels;

[DebuggerDisplay("Name = {Name}, Palette = {Palette}")]
public sealed class GameTextureInfo : IFixedState
{
    public required GameTexture Texture { get; set; }
    public string Name => Texture.Name;
    public int Width => Texture.Width;
    public int Height => Texture.Height;
    public required int XOffset { get; set; }
    public required int YOffset { get; set; }
    public byte XPanning { get; init; } // AI Assisted: raw Build sector panning, 1/256 of the tile
    public byte YPanning { get; init; } // AI Assisted: raw Build sector panning, 1/256 of the tile
    public required float Alpha { get; set; }
    public required float? XScale { get; set; }
    public required float? YScale { get; set; }
    public required int Palette { get; init; }
    public bool YUntiled { get; set; }
    public required TextureRenderingOptions RenderingOptions { get; set; }

    // AI Assisted: an independent copy, so that a view can change its tile without changing the shared original
    public GameTextureInfo Copy() => new()
    {
        Texture = Texture,
        XOffset = XOffset,
        YOffset = YOffset,
        XPanning = XPanning,
        YPanning = YPanning,
        Alpha = Alpha,
        XScale = XScale,
        YScale = YScale,
        Palette = Palette,
        YUntiled = YUntiled,
        RenderingOptions = RenderingOptions
    };

    /// <summary>
    /// AI Assisted: a copy that measures its horizontal position from the other end of the wall,
    /// which is what a wall looks like in a mirror
    /// </summary>
    public GameTextureInfo WithMirroredX()
    {
        GameTextureInfo mirrored = Copy();
        mirrored.RenderingOptions ^= TextureRenderingOptions.MirrorX;
        return mirrored;
    }
}
