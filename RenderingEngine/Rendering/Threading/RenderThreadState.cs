using SoftwareRendererModels.RenderState;
using System.Numerics;
using Tooling;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Threading;

// AI Assisted
/// <summary>
/// Per-thread scratch state for one half of a parallelized <c>DrawScreenStep</c> call.
/// PortalRenderer owns two instances (one per thread) so the two halves never share mutable state.
/// </summary>
internal sealed unsafe class RenderThreadState : IDisposable
{
    private readonly AlignedMemoryPool _scratchPool;

    public RenderThreadState(int width, WallHelper wallHelper)
    {
        // as with the row distances, there is room to read a vector past the last column
        _scratchPool = AlignedMemoryPool.GeneratePool(width + Vector<int>.Count, 3);
        Scratch = new ColumnScratch((int*)_scratchPool.GetBucketPtr(0), (int*)_scratchPool.GetBucketPtr(1),
            (ushort*)_scratchPool.GetBucketPtr(2));
        WallHelper = wallHelper;
    }

    public ColumnScratch Scratch { get; }

    public WallHelper WallHelper { get; }

    // what this thread creates while drawing a frame. The other thread reads it until the frame ends.
    public readonly DynamicObjectPool<RenderablePortalWall> PortalWalls = new(static w => w.Reset());

    public readonly List<NeighborsToRender> SectorQueue = [];
    public readonly List<RenderablePortalWall> RenderableWalls = [];
    public readonly List<RenderablePortalWall> NeighborsForDepth = [];
    public readonly List<LayerWall> Walls = [];

    public void ResetFrame()
    {
        PortalWalls.Reset();
        WallHelper.ResetFrame();
    }

    public void Dispose() => _scratchPool.Dispose();
}
