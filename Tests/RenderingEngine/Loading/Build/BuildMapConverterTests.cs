using System.Runtime.InteropServices;
using BuildAssetLoader.Map;
using RenderingEngine.Loading.Build;
using RenderingEngine.Loading.Common;
using SoftwareRendererModels.FixedState;
using Xunit;

namespace Tests.RenderingEngine.Loading.Build;

// AI Assisted
public class BuildMapConverterTests
{
    [Theory]
    [InlineData((WallCStat)0, (WallCStat)0, false)]
    [InlineData((WallCStat)0, WallCStat.XFlipped, false)]
    [InlineData(WallCStat.XFlipped, (WallCStat)0, true)]
    [InlineData(WallCStat.XFlipped, WallCStat.XFlipped, true)]
    public void GetTextureInfo_SwappedBottomTakesXFlipFromDrawnWall(WallCStat drawnStat, WallCStat otherStat, bool mirrored)
    {
        WallType wall = CreateWall(drawnStat | WallCStat.BottomsInvisibleWallsSwapped);
        WallType otherWall = CreateWall(otherStat);

        TextureInfoBuilder lower = BuildMapConverter.GetTextureInfo(in wall, in otherWall, false, new AssetStore())!;

        Assert.Equal(mirrored, lower.RenderingOptions.HasFlag(TextureRenderingOptions.MirrorX));
        Assert.False(lower.RenderingOptions.HasFlag(TextureRenderingOptions.FlipX));
    }

    // two triangular sectors that share their first wall
    [Theory]
    [InlineData((WallCStat)0, false)]
    [InlineData(WallCStat.OneWayWall, true)]
    [InlineData(WallCStat.MaskingWall, false)]
    public void ExtractBuildMap_OnlyTwoSidedWallsAreOneWay(WallCStat stat, bool oneWay)
    {
        SectorType[] sectors = [CreateSector(0), CreateSector(3)];
        WallType[] walls =
        [
            MapWall(0, 0, 1, stat, nextSector: 1), MapWall(1024, 0, 2, 0), MapWall(0, 1024, 0, 0),
            MapWall(1024, 0, 4, 0, nextSector: 0), MapWall(0, 0, 5, 0), MapWall(1024, -1024, 3, WallCStat.OneWayWall)
        ];

        var assets = new AssetStore();
        var palettes = new PaletteTable();

        // the sky pass takes its tiles whether or not the map has a sky
        foreach (int tile in (int[])[0, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 93])
        {
            string name = BuildTextureImporter.ToTile((short)tile);
            assets.Add(name, new BuildTexture(name, 64, 64, new byte[64 * 64], palettes));
        }

        MapDefinition map = BuildMapConverter.ExtractBuildMap(CreateMap(sectors, walls), [], assets);

        Assert.Equal(oneWay, map.Sectors[0].Walls[0].IsOneWay);
        Assert.False(map.Sectors[1].Walls[0].IsOneWay);  // the other side of the wall is not flagged
        Assert.False(map.Sectors[1].Walls[2].IsOneWay);  // flagged, but with nothing behind it
    }

    private static SectorType CreateSector(short wallPtr) =>
        new(wallPtr, 3, -16384, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static WallType MapWall(int x, int y, short point2, WallCStat stat, short nextSector = -1) =>
        new(x, y, point2, -1, nextSector, stat, 0, 0, 0, 0, 8, 8, 0, 0, 0, 0, 0);

    private static MapFile CreateMap(SectorType[] sectors, WallType[] walls)
    {
        byte[] sectorBytes = MemoryMarshal.AsBytes(sectors.AsSpan()).ToArray();
        byte[] wallBytes = MemoryMarshal.AsBytes(walls.AsSpan()).ToArray();

        return new MapFile([.. sectorBytes, .. wallBytes], (0, sectorBytes.Length), (sectorBytes.Length, wallBytes.Length), (0, 0))
        {
            MapName = "test",
            Version = 7,
            StartingPosition = default!
        };
    }

    private static WallType CreateWall(WallCStat stat) =>
        new(0, 0, 0, 0, 0, stat, 0, 0, 0, 0, 8, 8, 0, 0, 0, 0, 0);
}
