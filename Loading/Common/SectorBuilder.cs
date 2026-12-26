using SoftwareRendererModels.Map;

namespace Loading.Common;

// AI Assisted
// mutable while a map loads. BuildAll() produces the read-only sectors with their walls, and the states they start with.
internal sealed class SectorBuilder
{
    public required int Id { get; set; }
    public required MapSectorSettings Settings { get; set; }
    public List<LineBuilder> Walls { get; } = [];
    public required int Floor { get; set; }
    public required int Ceiling { get; set; }
    public required TextureInfoBuilder FloorTexture { get; set; }
    public required TextureInfoBuilder CeilingTexture { get; set; }
    public required short FloorShade { get; set; }
    public required short CeilingShade { get; set; }

    /// <summary>for the walls without a shade of their own</summary>
    public required short WallShade { get; set; }

    public float? RotationCeiling { get; set; }
    public float? RotationFloor { get; set; }
    public float? CeilingSlope { get; set; }
    public float? FloorSlope { get; set; }

    /// <summary>
    /// the sectors of a map. Wall indices are numbered per map, and a sector's state is at its position in the list.
    /// </summary>
    public static (MapSector[] Sectors, SectorState[] States) BuildAll(List<SectorBuilder> builders)
    {
        var sectors = new MapSector[builders.Count];
        var states = new SectorState[builders.Count];
        int wallIndex = 0;

        for (int i = 0; i < sectors.Length; i++)
        {
            sectors[i] = builders[i].Build(i, ref wallIndex);
            states[i] = builders[i].BuildState();
        }

        return (sectors, states);
    }

    /// <param name="wallIndex">the index of the first wall. Moved past the walls of the sector.</param>
    public MapSector Build(int stateId, ref int wallIndex)
    {
        var walls = new MapWall[Walls.Count];

        for (int i = 0; i < walls.Length; i++)
        {
            walls[i] = Walls[i].Build(wallIndex++);
        }

        return new MapSector(Id, stateId, walls);
    }

    public SectorState BuildState() => new(
        Floor: Floor,
        Ceiling: Ceiling,
        FloorTexture: FloorTexture.Build(),
        CeilingTexture: CeilingTexture.Build(),
        FloorShade: FloorShade,
        CeilingShade: CeilingShade,
        WallShade: WallShade,
        FloorSlope: FloorSlope,
        CeilingSlope: CeilingSlope,
        FloorRotation: RotationFloor,
        CeilingRotation: RotationCeiling,
        Settings: Settings);
}
