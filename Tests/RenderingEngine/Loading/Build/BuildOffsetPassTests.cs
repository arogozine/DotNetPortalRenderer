using RenderingEngine.Loading.Build;
using RenderingEngine.Loading.Common;
using SoftwareRendererModels.FixedState;
using System.Numerics;
using Tests.RenderingEngine.Rendering;
using Xunit;
using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;

namespace Tests.RenderingEngine.Loading.Build;

// AI Assisted
public class BuildOffsetPassTests
{
    // the sector spans 0 to 128, the neighbor's floor is at 16, and the 64 texel tile is one texel per unit
    [Theory]
    [InlineData(112, false, false, 48)]  // masked: top of the opening
    [InlineData(144, false, false, 0)]
    [InlineData(144, false, true, 16)]   // masked, aligned on bottom: higher floor
    [InlineData(144, true, false, 16)]   // one-way: neighbor's ceiling
    [InlineData(144, true, true, 0)]     // one-way, aligned on bottom: own ceiling
    public void RecalculateOffsets_PortalMiddleIsAnchoredAsBuildDoes(int neighborCeiling, bool oneWay, bool alignBottom, int expected)
    {
        var assets = new AssetStore();
        assets.Add("solid", Solid(BGRA.White).Build().Texture);

        TextureInfoBuilder middle = WallTexture();
        middle.RenderingOptions = alignBottom ? TextureRenderingOptions.FromSectorBottom : TextureRenderingOptions.FromSectorTop;

        SectorBuilder sector = Sector(0, 0, 128, Wall(1, middle, oneWay));
        SectorBuilder neighbor = Sector(1, 16, neighborCeiling, Wall(0, WallTexture(), false));

        BuildOffsetPass.RecalculateOffsets([sector, neighbor], assets);

        Assert.Equal(expected, middle.YOffset);
    }

    private static TextureInfoBuilder WallTexture()
    {
        TextureInfoBuilder texture = Solid(BGRA.White);
        texture.XScale = 8;   // raw Build repeats
        texture.YScale = 16;

        return texture;
    }

    private static LineBuilder Wall(int sectorTo, TextureInfoBuilder middle, bool oneWay)
    {
        LineBuilder line = TestMaps.Wall(0, Vector2.Zero, Vector2.UnitX, middle, sectorTo);
        line.UpperTexture = WallTexture();
        line.LowerTexture = WallTexture();
        line.IsOneWay = oneWay;

        return line;
    }

    private static SectorBuilder Sector(int id, int floor, int ceiling, LineBuilder wall)
    {
        SectorBuilder sector = EmptySector(id);
        sector.Floor = floor;
        sector.Ceiling = ceiling;
        sector.Walls.Add(wall);

        return sector;
    }
}
