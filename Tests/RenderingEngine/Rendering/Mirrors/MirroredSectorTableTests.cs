using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine;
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

        MapSector? neighbor = table.EnterNeighbor(table.Table[0].Walls[2]);

        Assert.Same(table.Table[1], neighbor);
        Assert.Empty(table.FrameViews);
    }

    [Fact]
    public void Mirror_LeadsToACopyWithItsOwnIdAndTheRealSectorRemembered()
    {
        MirroredSectorTable table = CreateRoomPairTable();

        MapSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        Assert.NotSame(table.Table[0], copy);
        Assert.True(copy.Id >= 2);
        Assert.Same(copy, table.Table[copy.Id]);
        Assert.Equal(0, copy.StateId);
        Assert.NotEqual(0, table.Mirrors[copy.Id]!.ViewId);
    }

    [Fact]
    public void Copy_OfASectorWithAnotherStateId_HasTheStateIdOfItsSourceAndItsOwnId()
    {
        var room = new MapSector(0, stateId: 5,
        [
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(10, 0))
        ]);
        var table = new MirroredSectorTable([room], new WallFrameBuffer(), capacity: 16);

        MapSector first = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;
        MapSector second = table.EnterNeighbor(first.Walls[MirrorWallIndex])!;

        Assert.Equal((5, 5), (first.StateId, second.StateId));
        Assert.Equal(3, new HashSet<int> { room.Id, first.Id, second.Id }.Count);
        Assert.Null(table.Mirrors[room.Id]);
    }

    [Fact]
    public void Copy_WallsAreReflectedAndWindingRestored()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        MapSector room = table.Table[0];

        MapSector copy = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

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
        MapSector room = table.Table[0];
        Vector2 before = room.Walls[2].PointA;

        _ = table.EnterNeighbor(room.Walls[MirrorWallIndex]);

        Assert.Equal(before, room.Walls[2].PointA);
        Assert.Equal(1, room.Walls[2].Neighbor);
    }

    [Fact]
    public void Copy_PortalsLeadToCopiesOfTheNeighborsInTheSameView()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        MapSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        int neighborId = copy.Walls[2].Neighbor!.Value;
        MapSector neighborCopy = table.Table[neighborId];

        Assert.True(neighborId >= 2);
        Assert.Equal(1, neighborCopy.StateId);
        Assert.Equal(table.Mirrors[copy.Id]!.ViewId, table.Mirrors[neighborId]!.ViewId);

        // the copy of the neighbor sits on the other side of the reflected doorway
        AssertClose(new Vector2(25, 5), neighborCopy.Walls[0].PointA);
    }

    [Fact]
    public void SameMirrorTwice_ReturnsTheSameCopy()
    {
        MirroredSectorTable table = CreateRoomPairTable();

        MapSector first = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;
        MapSector second = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        Assert.Same(first, second);
    }

    [Fact]
    public void BeginFrame_KeepsTheCopies()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        MapSector first = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        table.BeginFrame();

        Assert.Same(first, table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex]));
        Assert.Single(table.FrameViews);
    }

    [Fact]
    public void MirrorInMirror_SecondReflectionRestoresWindingAndPlace()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        MapSector room = table.Table[0];
        MapSector first = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

        // the mirror seen inside the first reflection leads to a copy in a second view
        MapWall seenMirror = first.Walls[MirrorWallIndex];
        Assert.True(seenMirror.IsMirror);

        MapSector second = table.EnterNeighbor(seenMirror)!;

        Assert.NotSame(first, second);
        Assert.NotEqual(table.Mirrors[first.Id]!.ViewId, table.Mirrors[second.Id]!.ViewId);

        // reflected twice across the same line, the room is back where it started with its winding
        AssertClose(room.Walls[2].PointA, second.Walls[2].PointA);
        AssertClose(room.Walls[2].PointB, second.Walls[2].PointB);
    }

    [Fact]
    public void MirrorChain_StopsAfterExactlyMaxReflections()
    {
        MapSector room = CreateMapSector(0,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0)),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0)));
        var table = new MirroredSectorTable([room], new WallFrameBuffer(), capacity: 256);

        MapWall mirror = room.Walls[MirrorWallIndex];
        int reflections = 0;

        while (mirror.Neighbor is not null)
        {
            MapSector copy = table.EnterNeighbor(mirror)!;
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
        MapSector room = CreateMapSector(0,
            a, CreateLine(2, new Vector2(10, 5), new Vector2(0, 5)), b, CreateLine(3, new Vector2(0, 0), new Vector2(10, 0)));
        var table = new MirroredSectorTable([room], new WallFrameBuffer(), capacity: 16);

        MapSector first = table.EnterNeighbor(room.Walls[0])!;
        MapSector second = table.EnterNeighbor(first.Walls[2])!;

        // inside the first reflection the facing mirror is at x = 20, and reflecting across it moves the room by 20 more
        AssertClose(new Vector2(-20, 0), Vector2.Transform(Vector2.Zero, table.Mirrors[second.Id]!.InverseTransform));
    }

    [Fact]
    public void FullTable_PortalsPastTheLimitBecomeWalls()
    {
        MapSector room = CreateMapSector(0,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0)),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0)));
        var table = new MirroredSectorTable([room], new WallFrameBuffer(), capacity: 1);

        MapSector first = table.EnterNeighbor(room.Walls[0])!;

        Assert.Null(first.Walls[0].Neighbor);
    }

    // a one-way wall that can no longer lead on is a plain wall, which is only drawn once
    [Theory]
    [InlineData(1, false)]
    [InlineData(16, true)]
    public void Copy_OneWayPortalStaysOneWayOnlyWhileItLeadsOn(int capacity, bool leadsOn)
    {
        MapSector room = CreateMapSector(0,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0), sectorTo: 1, oneWay: true),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0)));
        (_, MapSector next) = CreateRoomPair();
        var table = new MirroredSectorTable(
            [room, next],
            new WallFrameBuffer(), capacity);

        MapSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

        Assert.Equal(leadsOn, copy.Walls[2].IsPortal);
        Assert.Equal(leadsOn, copy.Walls[2].IsOneWay);
    }

    [Fact]
    public void Copy_FloorAndCeilingTexturesMapBackToTheRealSector()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        MapSector room = table.Table[0];

        MapSector copy = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

        // a single reflection undoes itself
        Matrix3x2 inverse = table.Mirrors[copy.Id]!.InverseTransform;
        AssertClose(new Vector2(4, 1), Vector2.Transform(Vector2.Transform(new Vector2(4, 1), inverse), inverse));
        Assert.Equal(room.Walls[0].PointA, copy.FlatAlignPoint);
    }

    [Fact]
    public void Place_MirroredView_MovesBasicSpriteIntoTheView()
    {
        MirroredSectorTable table = CreateRoomPairTable();
        _ = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex]);
        MirrorView view = table.FrameViews[0];

        var spriteFrames = new SpriteFrameBuffer();
        TestSprite sprite = TestSprites.Basic(new Vector2(4, 2), index: 1);

        SpriteInstance copy = new SpriteTransform(spriteFrames, new SpriteViewSelector()).Place(sprite, new SpriteCamera(WallTestFactory.CreatePlayer(), 0f, view));

        Assert.NotEqual(sprite.Instance, copy);
        Assert.Equal(sprite.Index, copy.StateIndex);
        Assert.Same(sprite.State.Sprite, spriteFrames.For(copy).Sprite);

        // reflected across x = 10 the sprite stands at (16, 2); a player with sin 0 and cos 1 sees map x as depth and map -y as screen x
        AssertClose(new Vector2(-2, 16), spriteFrames.For(copy).Rotated);
        Assert.True(spriteFrames.For(copy).Flipped);
        Assert.False(spriteFrames.For(sprite).Flipped);
    }
}
