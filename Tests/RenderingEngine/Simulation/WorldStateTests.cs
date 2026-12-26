using RenderingEngine.Simulation;
using SoftwareRendererModels.Map;
using System.Numerics;
using Tests.RenderingEngine.Rendering;
using static Tests.RenderingEngine.Rendering.TestMaps;

namespace Tests.RenderingEngine.Simulation;

// AI Assisted
public class WorldStateTests
{
    private static SpriteState Sprite(int id) => TestSprites.Basic(new Vector2(id, 0), id);

    private static int[] VisibleIds(WorldState world) =>
        [.. world.Sprites.ToArray().Where(static sprite => sprite.Visible).Select(static sprite => sprite.Sprite.Id)];

    [Fact]
    public void Set_SectorAndSprite_LeavesTheMapAsItWasLoaded()
    {
        MapData map = Room(512).WithSprites(Sprite(1));
        var world = new WorldState(map);

        world.SetSector(0, world.Sector(0) with { Floor = 24.5f });
        world.SetSprite(0, world.Sprites[0] with { Height = 8f });

        Assert.Equal((24.5f, 8f), (world.Sector(0).Floor, world.Sprites[0].Height));
        Assert.Equal((0f, 0f), (map.InitialSectors[0].Floor, map.InitialSprites[0].Height));
    }

    [Fact]
    public void Spawn_AfterARemoval_ReusesTheSlot()
    {
        var world = new WorldState(Room(512).WithSprites(Sprite(1), Sprite(2)));

        world.Remove(0);
        Assert.Equal([2], VisibleIds(world));

        Assert.Equal(0, world.Spawn(Sprite(3)));
        Assert.Equal(2, world.Spawn(Sprite(4)));
        Assert.Equal([3, 2, 4], VisibleIds(world));
    }

    [Fact]
    public void Spawn_WhenASpriteIsOnlyHidden_KeepsItsSlot()
    {
        var world = new WorldState(Room(512).WithSprites(Sprite(1)));

        world.SetSprite(0, world.Sprites[0] with { Visible = false });

        Assert.Equal(1, world.Spawn(Sprite(2)));
        Assert.Equal(1, world.Sprites[0].Sprite.Id);
    }

    [Fact]
    public void Remove_Twice_FreesTheSlotOnce()
    {
        var world = new WorldState(Room(512).WithSprites(Sprite(1)));

        world.Remove(0);
        world.Remove(0);

        Assert.Equal([0, 1], new[] { world.Spawn(Sprite(2)), world.Spawn(Sprite(3)) });
    }

    [Fact]
    public void Spawn_ManySprites_KeepsTheEarlierOnes()
    {
        var world = new WorldState(Room(512));

        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(i, world.Spawn(Sprite(i)));
        }

        Assert.Equal(Enumerable.Range(0, 100), VisibleIds(world));
        _ = Assert.Throws<IndexOutOfRangeException>(() => world.SetSprite(100, Sprite(100)));
    }
}
