using SoftwareRendererModels.FixedState;
using RenderingEngine.Loading.Common;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
internal static class RenderTestHelpers
{
    public static TextureInfoBuilder Solid(BGRA color) => new()
    {
        Texture = new DoomTexture("solid", 64, 64, Enumerable.Repeat(color, 64 * 64).ToArray()),
        XOffset = 0,
        YOffset = 0,
        Alpha = 1f,
        XScale = null,
        YScale = null,
        Palette = 0,
        RenderingOptions = TextureRenderingOptions.None
    };

    public static bool Is(uint pixel, BGRA color)
    {
        var p = new BGRA(pixel);
        return Math.Abs(p.R - color.R) < 8 && Math.Abs(p.G - color.G) < 8 && Math.Abs(p.B - color.B) < 8;
    }
}
