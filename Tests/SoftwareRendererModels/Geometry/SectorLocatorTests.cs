using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using Loading.Common;
using Tests.RenderingEngine.Rendering;

namespace Tests.SoftwareRendererModels.Geometry;

// AI Assisted
public class SectorLocatorTests
{
    private static SectorDefinition Square(int id, float left, float size, int? eastNeighbor = null)
    {
        SectorBuilder sector = Polygon(id, new(left, 100), new(left, 100 + size), new(left + size, 100 + size), new(left + size, 100));
        sector.Walls[2].SectorTo = eastNeighbor;

        return sector.Build();
    }

    private static RenderableSector[] Renderable(params SectorDefinition[] sectors) =>
        [.. sectors.Select(TestSectors.Parse)];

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
        Assert.Null(SectorLocator.FindInnermost([Square(0, 100, 100)], new Vector2(900f, 150f)));
    }

    // unlike FindFirst, whichever sector comes first in the map
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FindInnermost_SectorInsideAnother_ReturnsTheIdOfTheInnerOne(bool innerFirst)
    {
        SectorDefinition inner = Square(7, 120, 20);
        SectorDefinition outer = Square(3, 100, 100);
        SectorDefinition[] sectors = innerFirst ? [inner, outer] : [outer, inner];

        Assert.Equal(7, SectorLocator.FindInnermost(sectors, new Vector2(130f, 110f)));
        Assert.Equal(3, SectorLocator.FindInnermost(sectors, new Vector2(180f, 180f)));
    }
}
