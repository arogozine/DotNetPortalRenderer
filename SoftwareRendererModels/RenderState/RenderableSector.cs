using SoftwareRendererModels.FixedState;
using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Id = {Id}")]
public sealed class RenderableSector
{
    public required SectorDefinition Definition { get; init; }
    public required RenderableWall[] Walls { get; init; }

    public int Id => Definition.Id;
    public GameTextureInfo FloorTexture => Definition.FloorTexture;
    public GameTextureInfo CeilingTexture => Definition.CeilingTexture;
    public MapSectorSettings Settings => Definition.Settings;
    public int Floor => Definition.Floor;
    public int Ceiling => Definition.Ceiling;
    public short FloorShade => Definition.FloorShade;
    public short CeilingShade => Definition.CeilingShade;
    public float? RotationFloor => Definition.RotationFloor;
    public float? RotationCeiling => Definition.RotationCeiling;
    public float? CeilingSlope => Definition.CeilingSlope;
    public float? FloorSlope => Definition.FloorSlope;

    /// <summary>
    /// the sector and its walls for a definition. <paramref name="nextWallIndex"/> is called once per wall.
    /// </summary>
    public static RenderableSector Create(SectorDefinition definition, Func<int> nextWallIndex)
    {
        RenderableWall[] walls = new RenderableWall[definition.Walls.Count];

        var sector = new RenderableSector
        {
            Definition = definition,
            Walls = walls
        };

        for (int i = 0; i < walls.Length; i++)
        {
            walls[i] = new RenderableWall
            {
                Sector = sector,
                Line = definition.Walls[i],
                Index = nextWallIndex()
            };
        }

        return sector;
    }
}
