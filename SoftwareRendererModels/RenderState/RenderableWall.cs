using SoftwareRendererModels.FixedState;
using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Id = {Id}")]
public sealed class RenderableWall : IWallLike
{
    public required LineDefinition Line { get; init; }
    public required RenderableSector Sector { get; init; }
    public int? Neighbor => Line.SectorTo;


    public int Id => Line.Id;
    public GameTextureInfo? UpperTexture => Line.UpperTexture;
    public GameTextureInfo? MiddleTexture => Line.MiddleTexture;
    public GameTextureInfo? LowerTexture => Line.LowerTexture;
    public Vector2 PointA => Line.PointA;
    public Vector2 PointB => Line.PointB;
    public int? SectorTo => Line.SectorTo;
    public short? Shade => Line.UpperShade;
    public short? LowerShade => Line.LowerShade;
    public bool TwoSided => Line.TwoSided;
    public bool IsMirror => Line.IsMirror;
    public bool IsPortal => Neighbor.HasValue;
    public bool Traversable => Line.Traversable;


    public bool IntersectsView { get; set; }
    public bool Flipped { get; set; }

    /// <summary>
    /// Rotated PointA
    /// </summary>
    public Vector2 R1 { get; set; }

    /// <summary>
    /// Rotated PointB
    /// </summary>
    public Vector2 R2 { get; set; }

    /// <summary>
    /// AI Assisted: slope reference line (first wall) of the neighbor sector, rotated into the space this wall is rendered in
    /// </summary>
    public Vector2 NeighborSlopeRef1 { get; set; }

    public Vector2 NeighborSlopeRef2 { get; set; }

    /// <summary>
    /// Rotated & Clipped PointA
    /// </summary>
    public Vector2 C1 { get; set; }

    /// <summary>
    /// Rotated & Clipped PointB
    /// </summary>
    public Vector2 C2 { get; set; }

    public int XLeft { get; set; }
    public int XRight { get; set; }
    public int YLeftCeil { get; set; }
    public int YLeftFloor { get; set; }
    public int YRightCeil { get; set; }
    public int YRightFloor { get; set; }
    public int YLeftCeilSloped { get; set; }
    public int YLeftFloorSloped { get; set; }
    public int YRightCeilSloped { get; set; }
    public int YRightFloorSloped { get; set; }
    public float Length { get; set; }
    public float AvgDepth { get; set; }


    public int CacheFrame { get; set; } = -1;
    public WallCacheState CacheState { get; set; } = WallCacheState.None;

    public bool HasCachedState(int frame, WallCacheState flag) =>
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
