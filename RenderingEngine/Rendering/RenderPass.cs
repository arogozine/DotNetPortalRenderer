using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;
using SoftwareRendererModels.FixedState;
using Tooling;

namespace RenderingEngine.Rendering;

// AI Assisted
/// <summary>
/// what every pass of one renderer draws into and reads from
/// </summary>
internal sealed unsafe class FrameResources
{
    public required int PixelWidth { get; init; }
    public required int PixelHeight { get; init; }
    public required void* Buffer { get; init; }
    public required AlignedMemoryPool MemoryPool { get; init; }
    /// <summary>distance factor of each screen row, and of the bottom edge. Its length follows the height, unlike the buckets.</summary>
    public required float* RowDistances { get; init; }
    public required DynamicAlignedMemoryPool SpriteCacheMemoryPool { get; init; }
    public required WallFrameBuffer WallFrames { get; init; }
    public required SpriteFrameBuffer SpriteFrames { get; init; }
    public required TextureStore Textures { get; init; }
    public required AssetStore Assets { get; init; }
}

// AI Assisted
/// <summary>
/// base of the passes. Holds the frame resources in fields, so that hot loops reach them directly.
/// </summary>
internal abstract unsafe class RenderPass
{
    protected readonly int PixelWidth;
    protected readonly int PixelHeight;
    protected readonly void* Buffer;
    protected readonly AlignedMemoryPool MemoryPool;
    protected readonly float* RowDistances;
    protected readonly DynamicAlignedMemoryPool SpriteCacheMemoryPool;
    protected readonly WallFrameBuffer WallFrames;
    protected readonly SpriteFrameBuffer SpriteFrames;
    protected readonly TextureStore Textures;
    protected readonly AssetStore Assets;

    protected RenderPass(FrameResources resources)
    {
        PixelWidth = resources.PixelWidth;
        PixelHeight = resources.PixelHeight;
        Buffer = resources.Buffer;
        MemoryPool = resources.MemoryPool;
        RowDistances = resources.RowDistances;
        SpriteCacheMemoryPool = resources.SpriteCacheMemoryPool;
        WallFrames = resources.WallFrames;
        SpriteFrames = resources.SpriteFrames;
        Textures = resources.Textures;
        Assets = resources.Assets;
    }
}
