using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;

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

    /// <summary>the eye of a player. By default it looks along +X from the first sector.</summary>
    public static PlayerFrame PlayerAt(float x, float y, float z = 41f, float sin = 0f, float cos = 1f, float animationSeconds = 0f) =>
        new() { Sector = 0, Sin = sin, Cos = cos, X = x, Y = y, Z = z, AnimationSeconds = animationSeconds };

    public static DoomRenderer CreateDoomRenderer(int width, int height, RenderableSector[] sectors, RenderableSprite[]? sprites = null, TextureStore? textures = null) =>
        new(width, height, textures ?? new TextureStore()) { Sprites = sprites ?? [], Sectors = sectors };

    public static BuildRenderer CreateBuildRenderer(int width, int height, RenderableSector[] sectors, RenderableSprite[]? sprites = null) =>
        new(width, height, new TextureStore()) { Sprites = sprites ?? [], Sectors = sectors };

    public static bool Is(uint pixel, BGRA color)
    {
        var p = new BGRA(pixel);
        return Math.Abs(p.R - color.R) < 8 && Math.Abs(p.G - color.G) < 8 && Math.Abs(p.B - color.B) < 8;
    }
}
