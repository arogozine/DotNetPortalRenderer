using RenderingEngine.Engine;
using SoftwareRendererModels;
using Tooling;

namespace RenderingEngine.Tooling;

/// <summary>
/// PortalRender needs a lot of temporary objects.
/// Object Pool is used to prevent GC pauses by re-using temporary objects.
/// </summary>
internal static class ObjectPool
{
    public static readonly SimpleObjectPool<RenderWindowSpriteSnapshot> RenderWindowSpriteSnapshot
        = new(EngineConstants.MaxRenderDepth, ClearSnapshot);

    public static readonly DynamicObjectPool<HashSet<int>> HashSet = new(static (x) => x.Clear());

    public static readonly DynamicObjectPool<Queue<int>> Queue = new(static (x) => x.Clear());

    public static readonly PortalPlayerSnapshot PortalPlayerSnapshot = new();

    public static readonly DynamicObjectPool<FloorSpriteWallInfo> FloorSpriteWallInfo
        = new(ClearSnapshot);

    public static readonly DynamicObjectPool<RenderWindowWallSnapshot> RenderWindowWallSnapshot
        = new(ClearSnapshot);

    public static readonly DynamicObjectPool<NeighborsToRender> NeighborsToRender
        = new(static n => n.Reset());

    public static readonly QuickArrayPool<RenderableWall> RotatedWallArrayPool = new();

    /// <summary>
    /// AI Assisted: copies of sprites for the mirrored views
    /// </summary>
    public static readonly DynamicObjectPool<RenderableBasicSprite> MirroredBasicSprite
        = new(static () => new RenderableBasicSprite { Sprite = null! }, static s => s.Sprite = null!);

    public static readonly DynamicObjectPool<RenderableWallSprite> MirroredWallSprite
        = new(static () => new RenderableWallSprite { Sprite = null! }, static s => s.Sprite = null!);

    public static readonly DynamicObjectPool<RenderableFloorSprite> MirroredFloorSprite
        = new(static () => new RenderableFloorSprite { Sprite = null! }, ClearMirroredFloorSprite);

    public static readonly QuickArrayPool<RenderableSprite> MirroredSpriteArrayPool = new();

    public static readonly QuickArrayPool<RenderablePortalWall> RenderablePortalWall = new();

    public static readonly DynamicObjectPool<RenderablePortalWall> RenderablePortalWallPool = new(static r => r.Reset());

    internal static void Clear()
    {
        HashSet.Clear();
        RenderWindowSpriteSnapshot.Reset();
        FloorSpriteWallInfo.Reset();
        RenderWindowWallSnapshot.Reset();
        NeighborsToRender.Reset();
        RotatedWallArrayPool.ClearAndOptimize();
        MirroredBasicSprite.Reset();
        MirroredWallSprite.Reset();
        MirroredFloorSprite.Reset();
        MirroredSpriteArrayPool.ClearAndOptimize();
        RenderablePortalWall.ClearAndOptimize();
        RenderablePortalWallPool.Reset();
    }

    private static void ClearMirroredFloorSprite(RenderableFloorSprite s)
    {
        s.Sprite = null!;
        s.Wall1 = s.Wall2 = s.Wall3 = s.Wall4 = null;
    }

    private static void ClearSnapshot(FloorSpriteWallInfo floorSpriteWallInfo)
    {
        floorSpriteWallInfo.IntersectsView = false;
        floorSpriteWallInfo.YLeftFloor = default;
        floorSpriteWallInfo.YRightFloor = default;
        floorSpriteWallInfo.XLeft = default;
        floorSpriteWallInfo.XRight = default;
    }

    private static void ClearSnapshot(RenderWindowSpriteSnapshot s)
    {
        s.Depth = s.XRight = s.XLeft = s.RenderDepth = default;
    }

    private static void ClearSnapshot(RenderWindowWallSnapshot rw)
    {
        rw.Depth = 0;
        rw.Wall = null!;
        rw.XLeft = 0;
        rw.Offset = 0;
        rw.XRight = 0;
    }
}