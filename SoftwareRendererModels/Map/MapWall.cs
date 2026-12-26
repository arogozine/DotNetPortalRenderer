using SoftwareRendererModels.Assets;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace SoftwareRendererModels.Map;

/// <summary>
/// one side of a line, seen from the sector it belongs to. A record only for <c>with</c>: two walls are never equal.
/// AI Assisted
/// </summary>
[DebuggerDisplay("Id = {Id}, Neighbor = {Neighbor}")]
public sealed record MapWall
{
    public required int Id { get; init; }

    /// <summary>
    /// Position in the renderer's <c>WallFrameBuffer</c>. Map walls are at or above zero, walls of mirrored copies below zero.
    /// </summary>
    public required int Index { get; init; }

    /// <summary>set by the constructor of the sector</summary>
    public MapSector Sector { get; internal set; } = null!;

    public required Vector2 PointA { get; init; }
    public required Vector2 PointB { get; init; }

    /// <summary>the sector behind the wall</summary>
    public required int? Neighbor { get; init; }

    public required GameTextureInfo? UpperTexture { get; init; }
    public required GameTextureInfo? MiddleTexture { get; init; }
    public required GameTextureInfo? LowerTexture { get; init; }

    /// <summary>of the upper and middle texture. Null when they are lit by the sector, with <see cref="SectorState.WallShade"/>.</summary>
    public short? Shade { get; init; }

    /// <summary>of the lower texture. Null when it is lit by the sector, with <see cref="SectorState.WallShade"/>.</summary>
    public short? LowerShade { get; init; }

    public bool TwoSided { get; init; }
    public bool IsMirror { get; init; }
    public bool IsOneWay { get; init; }  // two-sided, but drawn solid and not seen through
    public bool Traversable { get; init; }

    public bool IsPortal => Neighbor.HasValue;

    public bool Equals(MapWall? other) => ReferenceEquals(this, other);

    public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);
}
