using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine;
using RenderingEngine.Loading;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Sprites;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Mirrors;

// AI Assisted
public class MirroredSectorTableTests
{
    private const int MirrorWallIndex = 0;

    [Fact]
    public void RealPortal_LeadsToTheRealNeighbor()
    {
        MirroredSectorTable table = CreateRoomPairTable();

        RenderableSector? neighbor = table.EnterNeighbor(table.Table[0].Walls[2]);

        Assert.Same(table.Table[1], neighbor);
        Assert.Empty(table.FrameViews);
    }

    [Fact]
    public void Mirror_LeadsToACopyWithItsOwnIdAndTheRealSectorRemembered()
    {
        MirroredSectorTable table = CreateRoomPairTable();

        RenderableSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        Assert.NotSame(table.Table[0], copy);
        Assert.True(copy.Id >= 2);
        Assert.Same(copy, table.Table[copy.Id]);
        Assert.Equal(0, copy.Definition.Mirror!.SourceSectorId);
        Assert.NotEqual(0, copy.Definition.MirrorViewId);
    }

    [Fact]
    public void Copy_WallsAreReflectedAndWindingRestored()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        RenderableSector room = table.Table[0];

        RenderableSector copy = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

        // reflected across x = 10 the mirror stays where it is, with its end points swapped to keep the winding
        AssertClose(room.Walls[0].PointB, copy.Walls[0].PointA);
        AssertClose(room.Walls[0].PointA, copy.Walls[0].PointB);

        // the wall at x = 0 moves to x = 20
        AssertClose(new Vector2(20, 0), copy.Walls[2].PointA);
        AssertClose(new Vector2(20, 5), copy.Walls[2].PointB);

        Assert.All(copy.Walls, w => Assert.Same(copy, w.Sector));
    }

    [Fact]
    public void Copy_DoesNotChangeTheRealSector()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        RenderableSector room = table.Table[0];
        Vector2 before = room.Walls[2].PointA;

        _ = table.EnterNeighbor(room.Walls[MirrorWallIndex]);

        Assert.Equal(before, room.Walls[2].PointA);
        Assert.Equal(1, room.Walls[2].Neighbor);
    }

    [Fact]
    public void Copy_PortalsLeadToCopiesOfTheNeighborsInTheSameView()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        RenderableSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        int neighborId = copy.Walls[2].Neighbor!.Value;
        RenderableSector neighborCopy = table.Table[neighborId];

        Assert.True(neighborId >= 2);
        Assert.Equal(1, neighborCopy.Definition.Mirror!.SourceSectorId);
        Assert.Equal(copy.Definition.MirrorViewId, neighborCopy.Definition.MirrorViewId);

        // the copy of the neighbor sits on the other side of the reflected doorway
        AssertClose(new Vector2(25, 5), neighborCopy.Walls[0].PointA);
    }

    [Fact]
    public void SameMirrorTwice_ReturnsTheSameCopy()
    {
        MirroredSectorTable table = CreateRoomPairTable();

        RenderableSector first = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;
        RenderableSector second = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        Assert.Same(first, second);
    }

    [Fact]
    public void BeginFrame_KeepsTheCopies()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        RenderableSector first = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        table.BeginFrame();

        Assert.Same(first, table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex]));
        Assert.Single(table.FrameViews);
    }

    [Fact]
    public void MirrorInMirror_SecondReflectionRestoresWindingAndPlace()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        RenderableSector room = table.Table[0];
        RenderableSector first = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

        // the mirror seen inside the first reflection leads to a copy in a second view
        RenderableWall seenMirror = first.Walls[MirrorWallIndex];
        Assert.True(seenMirror.IsMirror);

        RenderableSector second = table.EnterNeighbor(seenMirror)!;

        Assert.NotSame(first, second);
        Assert.NotEqual(first.Definition.MirrorViewId, second.Definition.MirrorViewId);

        // reflected twice across the same line, the room is back where it started with its winding
        AssertClose(room.Walls[2].PointA, second.Walls[2].PointA);
        AssertClose(room.Walls[2].PointB, second.Walls[2].PointB);
    }

    [Fact]
    public void MirrorChain_StopsAfterExactlyMaxReflections()
    {
        RenderableSector room = GameRenderStateLoader.ParseMapSector(CreateMapSector(0,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0)),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0))));
        var table = new MirroredSectorTable([room], new WallFrameBuffer(), capacity: 256);

        RenderableWall mirror = room.Walls[MirrorWallIndex];
        int reflections = 0;

        while (mirror.Neighbor is not null)
        {
            RenderableSector copy = table.EnterNeighbor(mirror)!;
            reflections++;
            mirror = copy.Walls[MirrorWallIndex];
            Assert.True(reflections <= EngineConstants.MaxMirrorReflections);
        }

        Assert.Equal(EngineConstants.MaxMirrorReflections, reflections);
    }

    [Fact]
    public void TwoFacingMirrors_RoomRepeatsAtTwiceTheDistance()
    {
        var a = CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true);
        var b = CreateLine(1, new Vector2(0, 5), new Vector2(0, 0), sectorTo: 0, mirror: true);
        RenderableSector room = GameRenderStateLoader.ParseMapSector(CreateMapSector(0,
            a, CreateLine(2, new Vector2(10, 5), new Vector2(0, 5)), b, CreateLine(3, new Vector2(0, 0), new Vector2(10, 0))));
        var table = new MirroredSectorTable([room], new WallFrameBuffer(), capacity: 16);

        RenderableSector first = table.EnterNeighbor(room.Walls[0])!;
        RenderableSector second = table.EnterNeighbor(first.Walls[2])!;

        // inside the first reflection the facing mirror is at x = 20, and reflecting across it moves the room by 20 more
        AssertClose(new Vector2(-20, 0), Vector2.Transform(Vector2.Zero, second.Definition.Mirror!.InverseTransform));
    }

    [Fact]
    public void FullTable_PortalsPastTheLimitBecomeWalls()
    {
        RenderableSector room = GameRenderStateLoader.ParseMapSector(CreateMapSector(0,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0)),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0))));
        var table = new MirroredSectorTable([room], new WallFrameBuffer(), capacity: 1);

        RenderableSector first = table.EnterNeighbor(room.Walls[0])!;

        Assert.Null(first.Walls[0].Neighbor);
    }

    // a one-way wall that can no longer lead on is a plain wall, which is only drawn once
    [Theory]
    [InlineData(1, false)]
    [InlineData(16, true)]
    public void Copy_OneWayPortalStaysOneWayOnlyWhileItLeadsOn(int capacity, bool leadsOn)
    {
        SectorDefinition room = CreateMapSector(0,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0), sectorTo: 1, oneWay: true),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0)));
        (_, SectorDefinition next) = CreateRoomPair();
        var table = new MirroredSectorTable(
            [GameRenderStateLoader.ParseMapSector(room), GameRenderStateLoader.ParseMapSector(next)],
            new WallFrameBuffer(), capacity);

        RenderableSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        Assert.Equal(leadsOn, copy.Walls[2].IsPortal);
        Assert.Equal(leadsOn, copy.Walls[2].IsOneWay);
    }

    [Fact]
    public void Copy_FloorAndCeilingTexturesMapBackToTheRealSector()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        RenderableSector room = table.Table[0];

        RenderableSector copy = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

        // a single reflection undoes itself
        AssertClose(new Vector2(4, 1), Vector2.Transform(Vector2.Transform(new Vector2(4, 1), copy.Definition.Mirror!.InverseTransform), copy.Definition.Mirror!.InverseTransform));
        Assert.Equal(room.Walls[0].PointA, copy.Definition.FlatAlignPoint);
    }

    [Fact]
    public void Place_MirroredView_MovesBasicSpriteIntoTheView()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        _ = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex]);
        MirrorView view = table.FrameViews[0];

        var context = new RenderContext();
        var sprite = new RenderableBasicSprite
        {
            Index = 1,
            Sprite = new SpriteDefinition
            {
                Id = 1,
                SectorId = 0,
                Location = new Vector2(4, 2),
                Angle = 0f,
                Height = 0f,
                Texture = new GameTextureInfo
                {
                    Texture = new TestTexture(8, 8),
                    XOffset = 0,
                    YOffset = 0,
                    Alpha = 1f,
                    XScale = null,
                    YScale = null,
                    Palette = 0,
                    RenderingOptions = TextureRenderingOptions.None
                }
            }
        };

        RenderableSprite copy = new SpriteTransform(context).Place(sprite, new SpriteCamera(WallTestFactory.CreatePlayer(), view));

        Assert.NotSame(sprite, copy);
        Assert.Same(sprite.Sprite, copy.Sprite);
        Assert.IsType<RenderableBasicSprite>(copy);

        // reflected across x = 10 the sprite stands at (16, 2); a player with sin 0 and cos 1 sees map x as depth and map -y as screen x
        AssertClose(new Vector2(-2, 16), context.SpriteFrames.For(copy).Rotated);
        Assert.True(context.SpriteFrames.For(copy).Flipped);
        Assert.False(context.SpriteFrames.For(sprite).Flipped);
    }

    private sealed class TestTexture : GameTexture
    {
        public TestTexture(int width, int height) : base("test", width, height)
        {
        }
    }
}
