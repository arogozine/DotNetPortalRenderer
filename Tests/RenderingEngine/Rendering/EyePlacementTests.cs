using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
public class EyePlacementTests
{
    private const float Length = 256f;

    // a wedge with its tip at the origin, walls clockwise
    private static RenderableSector CreateWedge(float degrees, int firstWall)
    {
        (float sin, float cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        Vector2[] corners = [Vector2.Zero, new(Length * cos, Length * sin), new(Length, 0)];

        var sector = new SectorBuilder
        {
            Id = 0,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = Solid(BGRA.Green),
            CeilingTexture = Solid(BGRA.Blue),
            FloorShade = 255,
            CeilingShade = 255
        };

        for (int i = 0; i < corners.Length; i++)
        {
            int id = (firstWall + i) % corners.Length;

            sector.Walls.Add(new LineBuilder
            {
                Id = id,
                PointA = new LineVector(id, corners[id]),
                PointB = new LineVector((id + 1) % corners.Length, corners[(id + 1) % corners.Length]),
                SectorTo = null,
                UpperTexture = null,
                MiddleTexture = Solid(BGRA.White),
                LowerTexture = null,
                UpperShade = 255,
                LowerShade = 255
            });
        }

        return GameRenderStateLoader.ParseMapSector(sector.Build());
    }

    [Theory]
    [InlineData(5f, 0)]
    [InlineData(30f, 0)]
    [InlineData(30f, 1)]
    [InlineData(30f, 2)]
    [InlineData(50f, 0)]
    [InlineData(90f, 0)]
    public void KeepOffWalls_EyeInTheTipOfACorner_StaysInsideAndOffBothWalls(float degrees, int firstWall)
    {
        RenderableSector sector = CreateWedge(degrees, firstWall);

        foreach (Vector2 start in new[] { Vector2.Zero, new Vector2(0.02f, 0f), new Vector2(0.01f, 0.001f) })
        {
            var eye = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = start.X, Y = start.Y, Z = 41f };

            EyePlacement.KeepOffWalls(eye, [sector]);

            Vector2 position = new(eye.X, eye.Y);

            foreach (RenderableWall wall in sector.Walls)
            {
                Vector2 along = wall.PointB - wall.PointA;
                Vector2 inward = Vector2.Normalize(new Vector2(along.Y, -along.X));

                Assert.True(Vector2.Dot(position - wall.PointA, inward) >= EyePlacement.MinDistance * 0.99f,
                    $"eye {position} from {start} is {Vector2.Dot(position - wall.PointA, inward)} inside wall {wall.PointA} {wall.PointB}");
            }
        }
    }
}
