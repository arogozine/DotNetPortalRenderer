using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.Map;

/// <summary>
/// the shape of a sector and what it connects to. What can change is in its <see cref="SectorState"/>.
/// AI Assisted
/// </summary>
[DebuggerDisplay("Id = {Id}, StateId = {StateId}")]
public sealed class MapSector
{
    /// <param name="walls">walls that are not part of another sector. They become part of this one.</param>
    public MapSector(int id, int stateId, MapWall[] walls, Vector2? flatAlignPoint = null)
    {
        Id = id;
        StateId = stateId;
        Walls = walls;
        FlatAlignPoint = flatAlignPoint;

        foreach (MapWall wall in walls)
        {
            wall.Sector = this;
        }
    }

    /// <summary>index in the sector table of the view</summary>
    public int Id { get; }

    /// <summary>index of the sector's state. Mirrored copies share the state of the sector they were made from.</summary>
    public int StateId { get; }

    public MapWall[] Walls { get; }

    /// <summary>
    /// the point floor and ceiling textures are aligned to, in the coordinates of the real sector.
    /// Null means the start of the first wall.
    /// </summary>
    public Vector2? FlatAlignPoint { get; }
}
