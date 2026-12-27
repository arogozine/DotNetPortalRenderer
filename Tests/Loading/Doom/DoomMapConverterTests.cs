using DoomAssetLoader.Map;
using DoomAssetLoader.Wad;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Text;
using Loading.Doom;

namespace Tests.Loading.Doom;

/// <summary>
/// Loads the same map from the binary format and from UDMF: two square rooms joined at x = 256.
/// The west room is sector 0 (floor 0, light 160), the east one sector 1 (floor 24, light 96).
/// AI Assisted.
/// </summary>
public class DoomMapConverterTests
{
    private const string MapName = "MAP01";
    private const short WestLight = 160;
    private const short EastLight = 96;
    private const short FullShade = 255;
    private const int PortalLine = 2;

    private static readonly (int X, int Y)[] Vertices = [(0, 0), (0, 256), (256, 256), (256, 0), (512, 256), (512, 0)];

    // start, end, sector in front, sector behind. The front is to the right.
    private static readonly (int From, int To, int Front, int? Back)[] Lines =
        [(0, 1, 0, null), (1, 2, 0, null), (2, 3, 0, 1), (3, 0, 0, null), (2, 4, 1, null), (4, 5, 1, null), (5, 3, 1, null)];

    // the player's start, a radiation suit in the east room and one outside the map
    private static readonly (int X, int Y, int Type)[] Things = [(64, 128, 1), (384, 128, 2025), (1000, 1000, 2025)];

    private static LoadedGame Load(bool udmf, string eastCeiling = "FLAT", short eastLight = EastLight)
    {
        var assets = new AssetStore();

        foreach (string name in new[] { "FLAT", "WALL", "SKY1", "F_SKY1", "PLAYA0", "SUITA0" })
        {
            assets.Add(name, new DoomTexture(name, 64, 64, new BGRA[64 * 64]));
        }

        var wad = new WadFile();

        if (udmf)
        {
            AddLump(wad, LumpType.TextMap, Encoding.ASCII.GetBytes(TextMap(eastCeiling, eastLight)));
        }
        else
        {
            AddBinaryLumps(wad, eastCeiling, eastLight);
        }

        return new LoadedGame(WadReader.LoadDoomMap(wad, MapName, assets), GameResourceType.Doom, assets);
    }

    private static void AddLump(WadFile wad, string name, byte[] bytes) => wad.Lumps.Add(new WadLump(name, bytes)
    {
        MapName = MapName,
        IsMap = true,
        IsFlat = false,
        IsPatch = false,
        IsSprite = false
    });

    private static void AddBinaryLumps(WadFile wad, string eastCeiling, short eastLight)
    {
        const int NoSide = -1;
        const int Blocking = 1;
        const int TwoSided = 4;

        var vertices = new LumpWriter();
        var things = new LumpWriter();
        var sectors = new LumpWriter();
        var lines = new LumpWriter();
        var sides = new LumpWriter();
        int sideCount = 0;

        foreach ((int x, int y) in Vertices)
        {
            vertices.Numbers(x, y);
        }

        foreach ((int x, int y, int type) in Things)
        {
            things.Numbers(x, y, 90, type, 7);
        }

        sectors.Numbers(0, 128).Names("FLAT", "FLAT").Numbers(WestLight, 0, 0);
        sectors.Numbers(24, 100).Names("FLAT", eastCeiling).Numbers(eastLight, 0, 0);

        foreach ((int from, int to, int front, int? back) in Lines)
        {
            int right = AddSide(front, back is not null);
            int left = back is { } behind ? AddSide(behind, true) : NoSide;
            lines.Numbers(from, to, back is null ? Blocking : TwoSided, 0, 0, right, left);
        }

        AddLump(wad, LumpType.Vertexes, vertices.Bytes);
        AddLump(wad, LumpType.Things, things.Bytes);
        AddLump(wad, LumpType.Sectors, sectors.Bytes);
        AddLump(wad, LumpType.LineDefs, lines.Bytes);
        AddLump(wad, LumpType.SideDefs, sides.Bytes);

        int AddSide(int sector, bool portal)
        {
            sides.Numbers(0, 0).Names("WALL", "WALL", portal ? "-" : "WALL").Numbers(sector);
            return sideCount++;
        }
    }

    // numbers take two bytes and names eight
    private sealed class LumpWriter
    {
        private readonly List<byte> _bytes = [];

        public byte[] Bytes => [.. _bytes];

        public LumpWriter Numbers(params int[] values)
        {
            foreach (int value in values)
            {
                _bytes.AddRange(BitConverter.GetBytes((short)value));
            }

            return this;
        }

        public LumpWriter Names(params string[] values)
        {
            foreach (string value in values)
            {
                _bytes.AddRange(Encoding.ASCII.GetBytes(value.PadRight(8, '\0')));
            }

            return this;
        }
    }

    private static string TextMap(string eastCeiling, short eastLight)
    {
        var text = new StringBuilder("namespace = \"zdoom\";\n");
        int sideCount = 0;

        foreach ((int x, int y) in Vertices)
        {
            Block("vertex", $"x = {x}.0;", $"y = {y}.0;");
        }

        foreach ((int from, int to, int front, int? back) in Lines)
        {
            int frontSide = AddSide(front, back is not null);
            string behind = back is { } sector ? $"sideback = {AddSide(sector, true)};" : "blocking = true;";
            Block("linedef", $"v1 = {from};", $"v2 = {to};", $"sidefront = {frontSide};", behind);
        }

        Block("sector", "heightfloor = 0;", "heightceiling = 128;", "texturefloor = \"FLAT\";", "textureceiling = \"FLAT\";", $"lightlevel = {WestLight};");
        Block("sector", "heightfloor = 24;", "heightceiling = 100;", "texturefloor = \"FLAT\";", $"textureceiling = \"{eastCeiling}\";", $"lightlevel = {eastLight};");

        foreach ((int x, int y, int type) in Things)
        {
            Block("thing", $"x = {x}.0;", $"y = {y}.0;", "angle = 90;", $"type = {type};");
        }

        return text.ToString();

        int AddSide(int sector, bool portal)
        {
            Block("sidedef", $"sector = {sector};", "texturetop = \"WALL\";", "texturebottom = \"WALL\";",
                portal ? string.Empty : "texturemiddle = \"WALL\";");

            return sideCount++;
        }

        void Block(string name, params string[] lines) =>
            text.Append(name).Append("\n{\n").AppendJoin('\n', lines).Append("\n}\n");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadDoomMap_Walls_TakeTheLightOfTheirSector(bool udmf)
    {
        MapData map = Load(udmf).Map;

        Assert.Equal(2, map.Sectors.Length);
        AssertShades(map, 0, floor: WestLight, ceiling: WestLight, upper: WestLight, lower: WestLight);
        AssertShades(map, 1, floor: EastLight, ceiling: EastLight, upper: EastLight, lower: EastLight);
    }

    // 256 is full light, which is only limited to a byte for the flats
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadDoomMap_FullLight_IsClampedForFlatsOnly(bool udmf)
    {
        AssertShades(Load(udmf, eastLight: 256).Map, 1, floor: FullShade, ceiling: FullShade, upper: 256, lower: 256);
    }

    // every wall of a sector under the sky gets a full upper shade, also those that do not show the sky
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadDoomMap_SectorUnderTheSky_HasAFullyLitCeilingAndUpperShade(bool udmf)
    {
        MapData map = Load(udmf, eastCeiling: "F_SKY1").Map;

        Assert.Equal("SKY1", map.InitialSectors[1].CeilingTexture.Name);
        AssertShades(map, 0, floor: WestLight, ceiling: WestLight, upper: WestLight, lower: WestLight);
        AssertShades(map, 1, floor: EastLight, ceiling: FullShade, upper: FullShade, lower: EastLight);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadDoomMap_TwoSidedLine_JoinsBothSectors(bool udmf)
    {
        MapSector[] sectors = Load(udmf).Map.Sectors;

        MapWall west = Assert.Single(sectors[0].Walls, static wall => wall.Neighbor is not null);
        MapWall east = Assert.Single(sectors[1].Walls, static wall => wall.Neighbor is not null);

        Assert.Equal((PortalLine, 1, true), (west.Id, west.Neighbor, west.Traversable));
        Assert.Equal((PortalLine, 0, true), (east.Id, east.Neighbor, east.Traversable));
        Assert.Equal((west.PointA, west.PointB), (east.PointB, east.PointA));
        Assert.All(sectors.SelectMany(static sector => sector.Walls).Where(static wall => wall.Neighbor is null),
            static wall => Assert.False(wall.Traversable));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadDoomMap_PlayerAndSprites_AreInTheSectorsTheyStandIn(bool udmf)
    {
        MapData map = Load(udmf).Map;

        Assert.Equal(0, map.Player.Sector);
        Assert.Equal((64f, 128f, 64f), map.Player.Where);
        Assert.Equal([0, 1, -1], map.InitialSprites.Select(static sprite => sprite.SectorId));
        Assert.All(map.InitialSprites, static sprite => Assert.Null(sprite.Sprite.Shade));  // lit by their sector
    }

    // so that they follow a light that changes
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadDoomMap_Walls_HaveNoShadeOfTheirOwnExceptUnderTheSky(bool udmf)
    {
        MapSector[] sectors = Load(udmf, eastCeiling: "F_SKY1").Map.Sectors;

        Assert.All(sectors[0].Walls, static wall => Assert.Equal((null, null), (wall.Shade, wall.LowerShade)));
        Assert.All(sectors[1].Walls, static wall => Assert.Equal((FullShade, null), (wall.Shade, wall.LowerShade)));
    }

    [Fact]
    public void GetSectorToLineDefs_BinarySidedefs_ListsEachLineUnderTheSectorsItFaces()
    {
        Sidedef[] sideDefs = [new(8, 16, "-", "-", "WALL", 0), new(0, 0, "UPPER", "LOWER", "-", 1)];
        Linedef[] lineDefs =
        [
            new(0, 1, default, 0, 0, sidedefLeft: -1, sidedefRight: 0),
            new(1, 2, default, 0, 0, sidedefLeft: 1, sidedefRight: 0)
        ];

        var sectors = DoomMapConverter.GetSectorToLineDefs(lineDefs, sideDefs, 2);

        Assert.Equal([(0, true, null), (1, true, 1)],
            sectors[0].Select(static line => (line.LineDefId, line.Left, line.ParentSectorId)));
        Assert.Equal((null, "WALL", null), (sectors[0][0].UpperTexture, sectors[0][0].MiddleTexture, sectors[0][0].LowerTexture));
        Assert.Equal((8, 16), (sectors[0][0].XOffsetMid, sectors[0][0].YOffsetMid));

        DoomMapConverter.LineInfo back = Assert.Single(sectors[1]);
        Assert.Equal((1, false, 0), (back.LineDefId, back.Left, back.ParentSectorId));
        Assert.Equal(("UPPER", null, "LOWER"), (back.UpperTexture, back.MiddleTexture, back.LowerTexture));
    }

    // the shades that the sector and its walls are drawn with
    private static void AssertShades(MapData map, int sectorId, short floor, short ceiling, short upper, short lower)
    {
        MapSector sector = map.Sectors[sectorId];
        SectorState state = map.InitialSectors[sector.StateId];

        Assert.Equal((floor, ceiling), (state.FloorShade, state.CeilingShade));
        Assert.Equal(4, sector.Walls.Length);
        Assert.All(sector.Walls, wall => Assert.Equal((upper, lower), (wall.Shade ?? state.WallShade, wall.LowerShade ?? state.WallShade)));
    }
}
