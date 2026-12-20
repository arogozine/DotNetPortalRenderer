using RenderingEngine.Engine;
using SoftwareRendererModels.RenderState;
using Tooling;

namespace RenderingEngine.Memory;

/// <summary>
/// AI Assisted: PortalRender needs a lot of temporary objects. Each renderer owns one context, so renderers do not share pools.
/// Object Pool is used to prevent GC pauses by re-using temporary objects.
/// </summary>
internal sealed class RenderContext
{
    public readonly SimpleObjectPool<RenderWindowSpriteSnapshot> RenderWindowSpriteSnapshot
        = new(EngineConstants.MaxRenderDepth, ClearSnapshot);

    public readonly DynamicObjectPool<RenderWindowWallSnapshot> RenderWindowWallSnapshot
        = new(ClearSnapshot);

    public readonly DynamicObjectPool<NeighborsToRender> NeighborsToRender
        = new(static n => n.Reset());

    public readonly QuickArrayPool<RenderableWall> RotatedWallArrayPool = new();

    // AI Assisted: per-view state of the sprites, see SpriteFrameBuffer
    public readonly SpriteFrameBuffer SpriteFrames = new();

    // AI Assisted: per-view state of the walls, see WallFrameBuffer
    public readonly WallFrameBuffer WallFrames = new();

    /// <summary>
    /// AI Assisted: copies of sprites for the mirrored views
    /// </summary>
    public readonly DynamicObjectPool<RenderableBasicSprite> MirroredBasicSprite
        = new(static () => new RenderableBasicSprite { Sprite = null! }, static s => s.Sprite = null!);

    public readonly DynamicObjectPool<RenderableWallSprite> MirroredWallSprite
        = new(static () => new RenderableWallSprite { Sprite = null! }, static s => s.Sprite = null!);

    public readonly DynamicObjectPool<RenderableFloorSprite> MirroredFloorSprite
        = new(static () => new RenderableFloorSprite { Sprite = null! }, ClearMirroredFloorSprite);

    public readonly QuickArrayPool<RenderableSprite> MirroredSpriteArrayPool = new();

    public readonly QuickArrayPool<RenderablePortalWall> RenderablePortalWall = new();

    public readonly DynamicObjectPool<RenderablePortalWall> RenderablePortalWallPool = new(static r => r.Reset());

    internal void Clear()
    {
        RenderWindowSpriteSnapshot.Reset();
        RenderWindowWallSnapshot.Reset();
        NeighborsToRender.Reset();
        RotatedWallArrayPool.ClearAndOptimize();
        MirroredBasicSprite.Reset();
        MirroredWallSprite.Reset();
        MirroredFloorSprite.Reset();
        MirroredSpriteArrayPool.ClearAndOptimize();
        SpriteFrames.ResetCopies();
        RenderablePortalWall.ClearAndOptimize();
        RenderablePortalWallPool.Reset();
    }

    private static void ClearMirroredFloorSprite(RenderableFloorSprite s)
    {
        s.Sprite = null!;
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