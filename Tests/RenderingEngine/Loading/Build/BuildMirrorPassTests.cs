using RenderingEngine.Loading.Build;
using RenderingEngine.Loading.Common;
using SoftwareRendererModels.FixedState;
using System.Numerics;
using Xunit;
using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;

namespace Tests.RenderingEngine.Loading.Build;

// AI Assisted
public class BuildMirrorPassTests
{
    [Theory]
    [InlineData("TILE_560", false)]
    [InlineData("solid", true)]
    public void DetermineMirrors_OneWayMirrorIsNoLongerOneWay(string middleName, bool oneWay)
    {
        var assets = new AssetStore();
        assets.Add("TILE_503", new DoomTexture("TILE_503", 64, 64, new BGRA[64 * 64]));

        TextureInfoBuilder middle = Solid(BGRA.White);
        middle.Texture = new DoomTexture(middleName, 64, 64, new BGRA[64 * 64]);

        LineBuilder line = Wall(0, Vector2.Zero, Vector2.UnitX, middle, sectorTo: 1);
        line.IsOneWay = true;

        SectorBuilder sector = EmptySector();
        sector.Walls.Add(line);

        BuildMirrorPass.DetermineMirrors([sector], assets);

        Assert.Equal(oneWay, line.IsOneWay);
        Assert.Equal(!oneWay, line.IsMirror);
    }
}
