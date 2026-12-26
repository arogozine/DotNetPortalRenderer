using RenderingEngine.Loading.Build;
using RenderingEngine.Loading.Common;
using SoftwareRendererModels.FixedState;
using System.Numerics;
using Xunit;
using static Tests.RenderingEngine.Rendering.RenderTestHelpers;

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

        var line = new LineBuilder
        {
            Id = 0,
            PointA = new LineVector(0, Vector2.Zero),
            PointB = new LineVector(1, Vector2.UnitX),
            SectorTo = 1,
            UpperTexture = null,
            MiddleTexture = middle,
            LowerTexture = null,
            IsOneWay = true,
            UpperShade = 0,
            LowerShade = 0
        };
        var sector = new SectorBuilder
        {
            Id = 0,
            Settings = default,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = Solid(BGRA.White),
            CeilingTexture = Solid(BGRA.White),
            FloorShade = 0,
            CeilingShade = 0
        };
        sector.Walls.Add(line);

        BuildMirrorPass.DetermineMirrors([sector], assets);

        Assert.Equal(oneWay, line.IsOneWay);
        Assert.Equal(!oneWay, line.IsMirror);
    }
}
