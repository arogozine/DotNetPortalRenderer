using SoftwareRendererModels.RenderState;
using System.Numerics;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>
/// the per-view state of one wall. Stored by the renderer, not on <see cref="RenderableWall"/>, so walls can be shared between render threads.
/// </summary>
internal struct WallFrame
{
    public bool Initialized;

    public bool IntersectsView;

    /// <summary>Rotated PointA</summary>
    public Vector2 R1;

    /// <summary>Rotated PointB</summary>
    public Vector2 R2;

    /// <summary>Slope reference line (first wall) of the neighbor sector, rotated into the space this wall is rendered in</summary>
    public Vector2 NeighborSlopeRef1;
    public Vector2 NeighborSlopeRef2;

    /// <summary>Rotated and clipped PointA</summary>
    public Vector2 C1;

    /// <summary>Rotated and clipped PointB</summary>
    public Vector2 C2;

    public int XLeft;
    public int XRight;
    public int YLeftCeil;
    public int YLeftFloor;
    public int YRightCeil;
    public int YRightFloor;
    public int YLeftCeilSloped;
    public int YLeftFloorSloped;
    public int YRightCeilSloped;
    public int YRightFloorSloped;
    public float Length;
    public float AvgDepth;

    public int CacheFrame;
    public WallCacheState CacheState;

    public static readonly WallFrame Fresh = new() { Initialized = true, CacheFrame = -1 };

    public readonly bool HasCachedState(int frame, WallCacheState flag) =>
        CacheFrame == frame && (CacheState & flag) == flag;

    public void SetCachedState(int frame, WallCacheState flag)
    {
        if (CacheFrame != frame)
        {
            CacheFrame = frame;
            CacheState = flag;
        }
        else
        {
            CacheState |= flag;
        }
    }
}
