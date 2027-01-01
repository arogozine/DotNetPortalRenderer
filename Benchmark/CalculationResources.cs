using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;

namespace Benchmark;

/// <summary>
/// frame resources without anything to draw into, for benchmarks that only calculate.
/// AI Assisted
/// </summary>
internal static unsafe class CalculationResources
{
    public static FrameResources Create(int width, int height) => new()
    {
        PixelWidth = width,
        PixelHeight = height,
        Buffer = null,
        Columns = null!,
        ColumnAngles = null,
        RowDistances = null,
        SpriteCacheMemoryPool = null!,
        WallFrames = new WallFrameBuffer(),
        SpriteFrames = new SpriteFrameBuffer(),
        Textures = new TextureStore()
    };
}
