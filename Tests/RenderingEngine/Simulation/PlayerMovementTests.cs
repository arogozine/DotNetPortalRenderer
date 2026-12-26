using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine;
using Loading.Common;
using RenderingEngine.Simulation;
using Tests.RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Simulation;

/// <summary>
/// Where the player ends up in two square rooms, joined along x = 256. The west room is sector 0, with its floor at 0.
/// AI Assisted.
/// </summary>
public class PlayerMovementTests
{
    private const float PlayerHeight = MapConstants.PlayerHeight;

    private static MapData CreateRooms(int eastFloor = 0, float? eastSlope = null, bool traversable = true, params SpriteState[] sprites)
    {
        SectorBuilder west = Polygon(0, new(256, 256), new(256, 0), new(0, 0), new(0, 256));
        SectorBuilder east = Polygon(1, new(256, 0), new(256, 256), new(512, 256), new(512, 0));

        west.Walls[0].SectorTo = 1;
        west.Walls[0].Traversable = traversable;
        east.Walls[0].SectorTo = 0;
        east.Walls[0].Traversable = traversable;
        east.Floor = eastFloor;
        east.FloorSlope = eastSlope;
        east.Settings = eastSlope is null ? MapSectorSettings.None : MapSectorSettings.SlopeFloor;

        return Map(west, east).WithSprites(sprites);
    }

    private static PlayerState Move(MapData map, float x, float dx, float z = PlayerHeight, int sector = 0, WorldState? world = null)
    {
        var player = new PlayerState { Where = (x, 128f, z), Sector = sector };

        PlayerMovement.MovePlayer(player, map, world ?? new WorldState(map), dx, 0f);

        return player;
    }

    [Theory]
    [InlineData(24)]
    [InlineData(0)]
    [InlineData(-24)]
    public void MovePlayer_ThroughAPortal_EntersTheSectorAndStandsOnItsFloor(int eastFloor)
    {
        PlayerState player = Move(CreateRooms(eastFloor), x: 250f, dx: 12f);

        Assert.Equal(1, player.Sector);
        Assert.Equal((262f, 128f, eastFloor + PlayerHeight), player.Where);
    }

    [Fact]
    public void MovePlayer_IntoAPortalThatBlocks_StaysPut()
    {
        PlayerState player = Move(CreateRooms(traversable: false), x: 250f, dx: 12f);

        Assert.Equal(0, player.Sector);
        Assert.Equal((250f, 128f, PlayerHeight), player.Where);
    }

    // the floor falls by half a unit for each unit from the first wall, which is the portal
    [Fact]
    public void MovePlayer_OnASlope_FollowsTheFloor()
    {
        MapData map = CreateRooms(eastFloor: 24, eastSlope: 0.5f);

        PlayerState entered = Move(map, x: 250f, dx: 26f);
        PlayerState moved = Move(map, x: 276f, dx: 40f, z: entered.Where.Z, sector: 1);

        Assert.Equal(24f - 10f + PlayerHeight, entered.Where.Z, 0.001f);
        Assert.Equal(24f - 30f + PlayerHeight, moved.Where.Z, 0.001f);
    }

    // on a flat floor the height only changes when the player is below it
    [Theory]
    [InlineData(200f, 200f)]
    [InlineData(-10f, PlayerHeight)]
    public void MovePlayer_WithinAFlatSector_OnlyLiftsThePlayerOntoTheFloor(float z, float expected)
    {
        Assert.Equal(expected, Move(CreateRooms(), x: 100f, dx: 5f, z: z).Where.Z);
    }

    [Theory]
    [InlineData(32f, 24f + 32f + PlayerHeight)]  // the sprite is a floor for a player above it
    [InlineData(100f, 24f + PlayerHeight)]       // and nothing for one below
    public void MovePlayer_OntoAFloorSprite_StandsOnItWhenAboveIt(float height, float expected)
    {
        TestSprite platform = TestSprites.Floor(
            new Vector2(300, 100), new Vector2(300, 160), new Vector2(360, 100), new Vector2(360, 160), sector: 1, height: height);

        PlayerState player = Move(CreateRooms(eastFloor: 24, sprites: platform), x: 290f, dx: 20f, z: 24f + PlayerHeight, sector: 1);

        Assert.Equal(expected, player.Where.Z);
    }

    [Fact]
    public void MovePlayer_OntoAFloorSpriteThatIsNotVisible_StaysOnTheFloor()
    {
        SpriteState platform = TestSprites.Floor(
            new Vector2(300, 100), new Vector2(300, 160), new Vector2(360, 100), new Vector2(360, 160), sector: 1, height: 32f);

        PlayerState player = Move(CreateRooms(sprites: platform with { Visible = false }), x: 290f, dx: 20f, sector: 1);

        Assert.Equal(PlayerHeight, player.Where.Z);
    }

    // raised to below and above the eye
    [Theory]
    [InlineData(0f, 24f)]
    [InlineData(0f, 100f)]
    [InlineData(5f, 24f)]
    public void MovePlayer_AfterTheFloorWasRaised_StandsOnIt(float dx, float floor)
    {
        MapData map = CreateRooms();
        var world = new WorldState(map);
        world.SetSector(0, world.Sector(0) with { Floor = floor });

        Assert.Equal(floor + PlayerHeight, Move(map, x: 100f, dx, world: world).Where.Z);
    }

    [Theory]
    [InlineData(1, 32f + PlayerHeight)]
    [InlineData(-1, PlayerHeight)]  // outside the map, so it has no floor to be above
    public void MovePlayer_AfterAFloorSpriteWasMovedUnderThePlayer_StandsOnIt(int sectorId, float expected)
    {
        MapData map = CreateRooms(sprites: TestSprites.Floor(
            new Vector2(440, 100), new Vector2(440, 160), new Vector2(500, 100), new Vector2(500, 160), sector: 1, height: 32f));
        var world = new WorldState(map);
        Assert.Equal(PlayerHeight, Move(map, x: 320f, dx: 5f, sector: 1, world: world).Where.Z);

        world.SetSprite(0, world.Sprites[0] with { Location = new Vector2(330, 130), SectorId = sectorId });

        Assert.Equal(expected, Move(map, x: 320f, dx: 5f, sector: 1, world: world).Where.Z);
    }
}
