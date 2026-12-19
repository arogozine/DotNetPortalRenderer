using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Name = {Name}, Palette = {Palette}")]
public sealed class GameTextureInfo
{
    public required GameTexture Texture { get; init; }
    public string Name => Texture.Name;
    public int Width => Texture.Width;
    public int Height => Texture.Height;
    public required int XOffset { get; init; }
    public required int YOffset { get; init; }
    public byte XPanning { get; init; } // AI Assisted: raw Build sector panning, 1/256 of the tile
    public byte YPanning { get; init; } // AI Assisted: raw Build sector panning, 1/256 of the tile
    public required float Alpha { get; init; }
    public required float? XScale { get; init; }
    public required float? YScale { get; init; }
    public required int Palette { get; init; }
    public bool YUntiled { get; init; }
    public required TextureRenderingOptions RenderingOptions { get; init; }

    // AI Assisted: an independent copy, so that a view can change its tile without changing the shared original
    public GameTextureInfo Copy(GameTexture? texture = null, TextureRenderingOptions? renderingOptions = null) => new()
    {
        Texture = texture ?? Texture,
        XOffset = XOffset,
        YOffset = YOffset,
        XPanning = XPanning,
        YPanning = YPanning,
        Alpha = Alpha,
        XScale = XScale,
        YScale = YScale,
        Palette = Palette,
        YUntiled = YUntiled,
        RenderingOptions = renderingOptions ?? RenderingOptions
    };

    /// <summary>
    /// AI Assisted: a copy that measures its horizontal position from the other end of the wall,
    /// which is what a wall looks like in a mirror
    /// </summary>
    public GameTextureInfo WithMirroredX()
    {
        return Copy(renderingOptions: RenderingOptions ^ TextureRenderingOptions.MirrorX);
    }
}
