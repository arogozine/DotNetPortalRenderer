using RenderingEngine.Engine;
using RenderingEngine.MapLoader;
using RenderingEngine.Tooling;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    [Collection("MirrorPools")]
    public class MirroredSectorTableTests : IDisposable
    {
        private const int MirrorWallIndex = 0;

        public MirroredSectorTableTests() => ResetPools();

        public void Dispose() => ResetPools();

        private static void ResetPools()
        {
            ObjectPool.MirroredBasicSprite.Reset();
            ObjectPool.MirroredSpriteArrayPool.ClearAndOptimize();
        }

        private static Line CreateLine(int id, Vector2 a, Vector2 b, int? sectorTo = null, bool mirror = false) => new()
        {
            Id = id,
            PointA = new LineVector(id * 2, a),
            PointB = new LineVector((id * 2) + 1, b),
            SectorTo = sectorTo,
            UpperTexture = null,
            MiddleTexture = null,
            LowerTexture = null,
            UpperShade = 0,
            LowerShade = 0,
            IsMirror = mirror
        };

        private static MapSector CreateMapSector(int id, params Line[] lines)
        {
            var sector = new MapSector
            {
                Id = id,
                Settings = MapSectorSettings.None,
                Floor = 0,
                Ceiling = 128,
                FloorTexture = null!,
                CeilingTexture = null!,
                FloorShade = 0,
                CeilingShade = 0
            };

            sector.Walls.AddRange(lines);
            return sector;
        }

        /// <summary>
        /// A room whose first wall (x = 10) is a mirror that looks back into the room, with a doorway into a second room at x = 0
        /// </summary>
        private static MirroredSectorTable CreateTable()
        {
            RenderableSector room = GameRenderStateLoader.ParseMapSector(CreateMapSector(0,
                CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
                CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
                CreateLine(2, new Vector2(0, 5), new Vector2(0, 0), sectorTo: 1),
                CreateLine(3, new Vector2(0, 0), new Vector2(10, 0))));

            RenderableSector next = GameRenderStateLoader.ParseMapSector(CreateMapSector(1,
                CreateLine(4, new Vector2(0, 5), new Vector2(-5, 5)),
                CreateLine(5, new Vector2(-5, 5), new Vector2(-5, 0)),
                CreateLine(6, new Vector2(-5, 0), new Vector2(0, 0)),
                CreateLine(7, new Vector2(0, 0), new Vector2(0, 5), sectorTo: 0)));

            return new MirroredSectorTable([room, next], GameRenderStateLoader.ParseMapSector, capacity: 16);
        }

        private static void AssertClose(Vector2 expected, Vector2 actual)
        {
            Assert.Equal(expected.X, actual.X, 0.001f);
            Assert.Equal(expected.Y, actual.Y, 0.001f);
        }

        [Fact]
        public void RealPortal_LeadsToTheRealNeighbor()
        {
            MirroredSectorTable table = CreateTable();

            RenderableSector? neighbor = table.EnterNeighbor(table.Table[0].Walls[2]);

            Assert.Same(table.Table[1], neighbor);
            Assert.Empty(table.FrameViews);
        }

        [Fact]
        public void Mirror_LeadsToACopyWithItsOwnIdAndTheRealSectorRemembered()
        {
            MirroredSectorTable table = CreateTable();

            RenderableSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

            Assert.NotSame(table.Table[0], copy);
            Assert.True(copy.Id >= 2);
            Assert.Same(copy, table.Table[copy.Id]);
            Assert.Equal(0, copy.MapSector.Mirror!.SourceSectorId);
            Assert.NotEqual(0, copy.MapSector.MirrorViewId);
        }

        [Fact]
        public void Copy_WallsAreReflectedAndWindingRestored()
        {
            MirroredSectorTable table = CreateTable();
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
            MirroredSectorTable table = CreateTable();
            RenderableSector room = table.Table[0];
            Vector2 before = room.Walls[2].PointA;

            _ = table.EnterNeighbor(room.Walls[MirrorWallIndex]);

            Assert.Equal(before, room.Walls[2].PointA);
            Assert.Equal(1, room.Walls[2].Neighbor);
        }

        [Fact]
        public void Copy_PortalsLeadToCopiesOfTheNeighborsInTheSameView()
        {
            MirroredSectorTable table = CreateTable();
            RenderableSector copy = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

            int neighborId = copy.Walls[2].Neighbor!.Value;
            RenderableSector neighborCopy = table.Table[neighborId];

            Assert.True(neighborId >= 2);
            Assert.Equal(1, neighborCopy.MapSector.Mirror!.SourceSectorId);
            Assert.Equal(copy.MapSector.MirrorViewId, neighborCopy.MapSector.MirrorViewId);

            // the copy of the neighbor sits on the other side of the reflected doorway
            AssertClose(new Vector2(25, 5), neighborCopy.Walls[0].PointA);
        }

        [Fact]
        public void SameMirrorTwice_ReturnsTheSameCopy()
        {
            MirroredSectorTable table = CreateTable();

            RenderableSector first = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;
            RenderableSector second = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

            Assert.Same(first, second);
        }

        [Fact]
        public void BeginFrame_KeepsTheCopies()
        {
            MirroredSectorTable table = CreateTable();
            RenderableSector first = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex])!;

            table.BeginFrame();

            Assert.Same(first, table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex]));
            Assert.Single(table.FrameViews);
        }

        [Fact]
        public void MirrorInMirror_SecondReflectionRestoresWindingAndPlace()
        {
            MirroredSectorTable table = CreateTable();
            RenderableSector room = table.Table[0];
            RenderableSector first = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

            // the mirror seen inside the first reflection leads to a copy in a second view
            RenderableWall seenMirror = first.Walls[MirrorWallIndex];
            Assert.True(seenMirror.IsMirror);

            RenderableSector second = table.EnterNeighbor(seenMirror)!;

            Assert.NotSame(first, second);
            Assert.NotEqual(first.MapSector.MirrorViewId, second.MapSector.MirrorViewId);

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
            var table = new MirroredSectorTable([room], GameRenderStateLoader.ParseMapSector, capacity: 256);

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
            var table = new MirroredSectorTable([room], GameRenderStateLoader.ParseMapSector, capacity: 16);

            RenderableSector first = table.EnterNeighbor(room.Walls[0])!;
            RenderableSector second = table.EnterNeighbor(first.Walls[2])!;

            // inside the first reflection the facing mirror is at x = 20, and reflecting across it moves the room by 20 more
            AssertClose(new Vector2(-20, 0), Vector2.Transform(Vector2.Zero, second.MapSector.Mirror!.InverseTransform));
        }

        [Fact]
        public void FullTable_PortalsPastTheLimitBecomeWalls()
        {
            RenderableSector room = GameRenderStateLoader.ParseMapSector(CreateMapSector(0,
                CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
                CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
                CreateLine(2, new Vector2(0, 5), new Vector2(0, 0)),
                CreateLine(3, new Vector2(0, 0), new Vector2(10, 0))));
            var table = new MirroredSectorTable([room], GameRenderStateLoader.ParseMapSector, capacity: 1);

            RenderableSector first = table.EnterNeighbor(room.Walls[0])!;

            Assert.Null(first.Walls[0].Neighbor);
        }

        [Fact]
        public void Copy_FloorAndCeilingTexturesMapBackToTheRealSector()
        {
            MirroredSectorTable table = CreateTable();
            RenderableSector room = table.Table[0];

            RenderableSector copy = table.EnterNeighbor(room.Walls[MirrorWallIndex])!;

            // a single reflection undoes itself
            AssertClose(new Vector2(4, 1), Vector2.Transform(Vector2.Transform(new Vector2(4, 1), copy.MapSector.Mirror!.InverseTransform), copy.MapSector.Mirror!.InverseTransform));
            Assert.Equal(room.Walls[0].PointA, copy.MapSector.FlatAlignPoint);
        }

        [Fact]
        public void CreateMirroredCopy_MovesBasicSpriteIntoTheView()
        {
            MirroredSectorTable table = CreateTable();
            _ = table.EnterNeighbor(table.Table[0].Walls[MirrorWallIndex]);
            MirrorView view = table.FrameViews[0];

            var sprite = new RenderableBasicSprite
            {
                Sprite = new Sprite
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

            RenderableSprite copy = SpriteHelper.CreateMirroredCopy(sprite, WallTestFactory.CreatePlayer(), view);

            Assert.NotSame(sprite, copy);
            Assert.Same(sprite.Sprite, copy.Sprite);
            Assert.IsType<RenderableBasicSprite>(copy);

            // reflected across x = 10 the sprite stands at (16, 2); a player with sin 0 and cos 1 sees map x as depth and map -y as screen x
            AssertClose(new Vector2(-2, 16), copy.Rotated);
            Assert.True(copy.Flipped);
            Assert.False(sprite.Flipped);
        }

        private sealed class TestTexture : GameTexture
        {
            public TestTexture(int width, int height) : base("test", width, height)
            {
            }
        }
    }
}
