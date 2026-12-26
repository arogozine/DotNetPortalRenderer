using RenderingEngine.Snapshot;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
internal static unsafe class RenderTestHelpers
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
    public static Eye PlayerAt(float x, float y, float z = 41f, float sin = 0f, float cos = 1f) =>
        new() { Sector = 0, Sin = sin, Cos = cos, X = x, Y = y, Z = z };

    /// <summary>the input of a frame, for code that is tested without a renderer</summary>
    public static FrameContext FrameOf(Eye eye, RenderableSector[]? sectors = null, RenderableSprite[]? sprites = null) =>
        new(in eye, frame: 1, animationSeconds: 0f, sectors ?? [], sprites ?? [], sprites?.Length ?? 0);

    /// <summary>resources without anything to draw into, for code that only calculates</summary>
    public static FrameResources ResourcesWithoutBuffers(int width, int height, WallFrameBuffer? walls = null, SpriteFrameBuffer? sprites = null) => new()
    {
        PixelWidth = width,
        PixelHeight = height,
        Buffer = null,
        Columns = null!,
        ColumnAngles = null,
        RowDistances = null,
        SpriteCacheMemoryPool = null!,
        WallFrames = walls ?? new WallFrameBuffer(),
        SpriteFrames = sprites ?? new SpriteFrameBuffer(),
        Textures = null!
    };

    /// <summary>draws a frame at the start of the animations</summary>
    public static void* DrawFrame(this PortalRenderer renderer, Eye eye) => renderer.DrawFrame(in eye, animationSeconds: 0f);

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
