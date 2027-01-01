using System.Numerics;
using Tooling;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Threading;

// AI Assisted
/// <summary>
/// The scratch state for drawing sectors. Each <see cref="PortalRenderer"/> owns one, so that the strips of a
/// frame, which are drawn on different threads, share none of it.
/// </summary>
internal sealed unsafe class RenderThreadState : IDisposable
{
    private readonly AlignedMemoryPool _scratchPool;

    public RenderThreadState(int width, WallSelector wallSelector)
    {
        // as with the row distances, there is room to read a vector past the last column
        _scratchPool = AlignedMemoryPool.GeneratePool(width + Vector<int>.Count, 3);
        Scratch = new ColumnScratch(_scratchPool.GetBucketPtr<int>(0), _scratchPool.GetBucketPtr<int>(1),
            _scratchPool.GetBucketPtr<ushort>(2));
        WallSelector = wallSelector;
    }

    public ColumnScratch Scratch { get; }

    public WallSelector WallSelector { get; }

    // what drawing a frame creates. Kept until the frame ends.
    public readonly DynamicObjectPool<RenderablePortalWall> PortalWalls = new(static w => w.Reset());

    public readonly List<RenderablePortalWall> RenderableWalls = [];
    public readonly List<LeadingPortal> PortalsForDepth = [];
    public readonly List<LayerWall> Walls = [];

    public void ResetFrame()
    {
        PortalWalls.Reset();
        WallSelector.ResetFrame();
    }

    public void Dispose() => _scratchPool.Dispose();
}
