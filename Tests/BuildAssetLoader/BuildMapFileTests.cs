using BuildAssetLoader;
using BuildAssetLoader.Map;
using System.Runtime.CompilerServices;

namespace Tests;

// AI Assisted
public class BuildMapFileTests
{
    // version, starting position, then zero sectors, walls and sprites
    private static byte[] EmptyMap(uint version)
    {
        byte[] map = new byte[sizeof(uint) + Unsafe.SizeOf<StartingPosition>() + 3 * sizeof(ushort)];
        _ = BitConverter.TryWriteBytes(map, version);
        return map;
    }

    [Fact]
    public void LoadMapFile_LooseFile_UsesFileNameAsMapName()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();

        try
        {
            string path = Path.Combine(directory.FullName, "CUSTOM.map");
            File.WriteAllBytes(path, EmptyMap(7));

            MapFile map = BuildFileLoader.LoadMapFile(path);

            Assert.Equal("CUSTOM", map.MapName);
            Assert.Equal(7u, map.Version);
            Assert.Equal(0, map.Sectors.Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ParseMapFile_UnsupportedVersion_Throws()
    {
        Assert.Throws<NotSupportedException>(() => BuildFileParser.ParseMapFile("OLD.MAP", EmptyMap(6)));
    }

    [Theory]
    [InlineData("custom.map", true)]
    [InlineData("CUSTOM.MAP", true)]
    [InlineData("E1L1", false)]
    public void IsMapFileName_DetectsMapExtension(string value, bool expected)
    {
        Assert.Equal(expected, BuildFileParser.IsMapFileName(value));
    }
}
