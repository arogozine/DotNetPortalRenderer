using SoftwareRendererModels.FixedState;

namespace RenderingEngine.Loading.Common;

// AI Assisted
// mutable while a map loads. Build() produces the read-only GameTextureInfo.
internal sealed class TextureInfoBuilder
{
    public required GameTexture Texture { get; set; }
    public required int XOffset { get; set; }
    public required int YOffset { get; set; }
    public byte XPanning { get; set; }
    public byte YPanning { get; set; }
    public required float Alpha { get; set; }
    public required float? XScale { get; set; }
    public required float? YScale { get; set; }
    public required int Palette { get; set; }
    public bool YUntiled { get; set; }
    public required TextureRenderingOptions RenderingOptions { get; set; }

    public string Name => Texture.Name;
    public int Width => Texture.Width;
    public int Height => Texture.Height;

    public GameTextureInfo Build() => new()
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
}
