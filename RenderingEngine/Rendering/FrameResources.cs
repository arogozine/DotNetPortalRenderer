using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;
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
    /// <summary>the columns this renderer draws. All of them unless set.</summary>
    public ColumnRange Strip
    {
        get => _strip ?? new ColumnRange(0, PixelWidth);
        init => _strip = value;
    }
    private readonly ColumnRange? _strip;
    public required void* Buffer { get; init; }
    public required ColumnBuffers Columns { get; init; }
    /// <summary>the angle of each screen column from the view direction</summary>
    public required float* ColumnAngles { get; init; }
    /// <summary>distance factor of each screen row, and of the bottom edge. Its length follows the height, unlike the buckets.</summary>
    public required float* RowDistances { get; init; }
    public required DynamicAlignedMemoryPool SpriteCacheMemoryPool { get; init; }
    public required WallFrameBuffer WallFrames { get; init; }
    public required SpriteFrameBuffer SpriteFrames { get; init; }
    public required TextureStore Textures { get; init; }
}
