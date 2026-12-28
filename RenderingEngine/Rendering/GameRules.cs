using RenderingEngine.Rendering.Memory;
using SoftwareRendererModels.Assets;
using RenderingEngine.Rendering.Walls;
using RenderingEngine.Rendering.Textures;
using Tooling;

namespace RenderingEngine.Rendering;

// AI Assisted
/// <summary>
/// the parts of drawing that differ between Doom and Build
/// </summary>
internal abstract unsafe class GameRules
{
    protected readonly int PixelWidth;
    protected readonly int PixelHeight;
    protected readonly DynamicAlignedMemoryPool SpriteCacheMemoryPool;
    protected readonly WallFrameBuffer WallFrames;
    protected readonly ColumnWindow Window;
    protected readonly TexelColumns Texels;

    protected GameRules(FrameResources resources)
    {
        PixelWidth = resources.PixelWidth;
        PixelHeight = resources.PixelHeight;
        SpriteCacheMemoryPool = resources.SpriteCacheMemoryPool;
        WallFrames = resources.WallFrames;
        Window = resources.Columns.Window;
        Texels = resources.Columns.Texels;
    }

    // whether a transparent wall texture repeats vertically
    public virtual bool TransparentWallsTile => false;

    public abstract (float xOffset, float yOffset, XyOpts Opts) DetermineOffsets(
        GameTextureInfo textureInfo);

    /// <summary>how many times a sky texture repeats around the full circle</summary>
    public abstract int SkyRepeatCount { get; }

    public abstract TexturedSpans CalculateTransparentWall(
        in FrameContext frame,
        TransparentWall renderableWall,
        ushort* runsPtr);
}
