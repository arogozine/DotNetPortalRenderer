using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Simulation;

namespace Tests.RenderingEngine.Simulation;

// AI Assisted
public class SectorLocatorTests
{
    private static SectorDefinition Square(int id, float left, float size, int? eastNeighbor = null)
    {
        var texture = new GameTextureInfo
        {
            Texture = new DoomTexture("solid", 1, 1, [BGRA.White]),
            XOffset = 0,
            YOffset = 0,
            Alpha = 1f,
            XScale = null,
            YScale = null,
            Palette = 0,
            RenderingOptions = TextureRenderingOptions.None
        };
        var sector = new SectorDefinition
        {
            Id = id,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = texture,
            CeilingTexture = texture,
            FloorShade = 0,
            CeilingShade = 0
        };
        Vector2[] corners = [new(left, 100), new(left, 100 + size), new(left + size, 100 + size), new(left + size, 100)];

        for (int i = 0; i < corners.Length; i++)
        {
            sector.Walls.Add(new LineDefinition
            {
                Id = i,
                PointA = new LineVector(i, corners[i]),
                PointB = new LineVector((i + 1) % corners.Length, corners[(i + 1) % corners.Length]),
                SectorTo = i == 2 ? eastNeighbor : null,
                UpperTexture = null,
                MiddleTexture = texture,
                LowerTexture = null,
                UpperShade = 0,
                LowerShade = 0
            });
        }

        return sector;
    }

    private static RenderableSector[] Renderable(params SectorDefinition[] sectors) =>
        [.. sectors.Select(GameRenderStateLoader.ParseMapSector)];

    [Theory]
    [InlineData(150f, 0)]
    [InlineData(250f, 1)]
    [InlineData(900f, null)]
    public void FindFirst_Point_ReturnsTheContainingSector(float x, int? expected)
    {
        SectorDefinition[] sectors = [Square(0, 100, 100), Square(1, 200, 100)];

        Assert.Equal(expected, SectorLocator.FindFirst(sectors, new Vector2(x, 150f)));
    }

    [Fact]
    public void FindConnected_SectorBehindAPortal_IsFoundAndAnUnconnectedOneIsNot()
    {
        RenderableSector[] sectors = Renderable(Square(0, 100, 100, eastNeighbor: 1), Square(1, 200, 100), Square(2, 500, 100));

        Assert.Equal(1, SectorLocator.FindConnected(sectors, 0, new Vector2(250f, 150f)));
        Assert.Null(SectorLocator.FindConnected(sectors, 0, new Vector2(550f, 150f)));
    }

    [Fact]
    public void FindInnermost_PointOutsideEverySector_ReturnsNull()
    {
        Assert.Null(SectorLocator.FindInnermost(Renderable(Square(0, 100, 100)), new Vector2(900f, 150f)));
    }
}
