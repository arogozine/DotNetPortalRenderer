using Loading.Common;
using RenderingEngine;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Snapshot;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;

namespace Tests.RenderingEngine.Rendering;

/// <summary>
/// A sector or sprite that changes while playing has to look like one that was loaded that way.
/// Two rooms are joined by a doorway at x = 256. The player is in the west room, which has a mirror at x = 0.
/// AI Assisted.
/// </summary>
public unsafe class ChangedStateRenderTests
{
    private const int Width = 320;
    private const int Height = 200;

    private const MapSectorSettings AllSettings =
        MapSectorSettings.SlopeFloor | MapSectorSettings.SlopeCeiling | MapSectorSettings.RotateFloor | MapSectorSettings.RotateCeiling;

    // no symmetry, so that a texture that moves or turns shows
    private static TextureInfoBuilder Pattern(string name, uint seed)
    {
        var texels = new BGRA[64 * 64];

        for (int i = 0; i < texels.Length; i++)
        {
            uint block = (uint)((i % 64 / 8) + (i / 64 / 8 * 8)) * seed;
            texels[i] = new BGRA((byte)(80 + (block * 37 % 170)), (byte)(80 + (block * 91 % 170)), (byte)(80 + (block * 13 % 170)));
        }

        TextureInfoBuilder texture = Solid(BGRA.White);
        texture.Texture = new DoomTexture(name, 64, 64, texels);
        return texture;
    }

    private static readonly GameTextureInfo OtherTexture = Pattern("other", 11).Build();

    private static readonly Dictionary<string, Func<SectorState, SectorState>> SectorChanges = new()
    {
        [nameof(SectorState.Floor)] = static s => s with { Floor = s.Floor + 20.5f },
        [nameof(SectorState.Ceiling)] = static s => s with { Ceiling = s.Ceiling - 20.5f },
        [nameof(SectorState.FloorTexture)] = static s => s with { FloorTexture = OtherTexture },
        [nameof(SectorState.CeilingTexture)] = static s => s with { CeilingTexture = OtherTexture },
        [nameof(SectorState.FloorShade)] = static s => s with { FloorShade = 96 },
        [nameof(SectorState.CeilingShade)] = static s => s with { CeilingShade = 96 },
        [nameof(SectorState.WallShade)] = static s => s with { WallShade = 96 },
        [nameof(SectorState.FloorSlope)] = static s => s with { FloorSlope = 0.2f, Settings = s.Settings | MapSectorSettings.SlopeFloor },
        [nameof(SectorState.CeilingSlope)] = static s => s with { CeilingSlope = 0.2f, Settings = s.Settings | MapSectorSettings.SlopeCeiling },
        [nameof(SectorState.FloorRotation)] = static s => s with { FloorRotation = 0.7f, Settings = s.Settings | MapSectorSettings.RotateFloor },
        [nameof(SectorState.CeilingRotation)] = static s => s with { CeilingRotation = 0.7f, Settings = s.Settings | MapSectorSettings.RotateCeiling },
        [nameof(SectorState.Settings)] = static s => s with { Settings = s.Settings ^ AllSettings }
    };

    public static TheoryData<string, bool, bool> SectorCases()
    {
        var cases = new TheoryData<string, bool, bool>();

        foreach (string field in SectorChanges.Keys)
        {
            foreach (bool sloped in (bool[])[false, true])
            {
                cases.Add(field, sloped, false);
                cases.Add(field, sloped, true);
            }
        }

        return cases;
    }

    // lit by the sector, as Doom walls are
    private static LineBuilder Line(int id, Vector2 a, Vector2 b, int? sectorTo = null, bool mirror = false)
    {
        LineBuilder line = Wall(id, a, b, sectorTo is null ? Pattern("wall", 7) : null, sectorTo);
        line.UpperTexture = sectorTo is null ? null : Pattern("upper", 5);
        line.LowerTexture = sectorTo is null ? null : Pattern("lower", 3);
        line.UpperShade = null;
        line.LowerShade = null;
        line.IsMirror = mirror;

        return line;
    }

    private static MapData CreateMap()
    {
        SectorBuilder west = EmptySector(0, Pattern("floor", 17), Pattern("ceiling", 19));
        west.Walls.Add(Line(0, new(256, 256), new(256, 0), sectorTo: 1));
        west.Walls.Add(Line(1, new(256, 0), new(0, 0)));
        west.Walls.Add(Line(2, new(0, 0), new(0, 256), sectorTo: 0, mirror: true));
        west.Walls.Add(Line(3, new(0, 256), new(256, 256)));

        SectorBuilder east = EmptySector(1, Pattern("floor", 17), Pattern("ceiling", 19));
        east.Walls.Add(Line(4, new(256, 0), new(256, 256), sectorTo: 0));
        east.Walls.Add(Line(5, new(256, 256), new(512, 256)));
        east.Walls.Add(Line(6, new(512, 256), new(512, 0)));
        east.Walls.Add(Line(7, new(512, 0), new(256, 0)));

        return Map(west, east);
    }

    // the same map, loaded with other values
    private static MapData With(MapData map, SectorState[]? sectors = null, SpriteState[]? sprites = null) => new()
    {
        Player = map.Player,
        Sectors = map.Sectors,
        InitialSectors = sectors ?? map.InitialSectors,
        InitialSprites = sprites ?? map.InitialSprites
    };

    private static uint[] Draw(PortalRenderer renderer, GameSession session, bool mirrored)
    {
        var snapshot = new FrameSnapshot();
        session.CaptureInto(snapshot);
        snapshot.AnimationSeconds = 0f;
        snapshot.Eye = PlayerAt(64f, 120f, 64f, cos: mirrored ? -1f : 1f);

        new Span<uint>(renderer.Buffer, Width * Height).Clear();

        return new ReadOnlySpan<uint>(renderer.DrawFrame(snapshot), Width * Height).ToArray();
    }

    // the renderer draws a frame before the change, so whatever it keeps from that one would show
    private static void AssertLooksLoaded(MapData start, MapData expected, Action<GameSession> change, GameResourceType game, bool mirrored, string label)
    {
        var session = new GameSession(new LoadedGame(start, game, new AssetStore()));
        var loaded = new GameSession(new LoadedGame(expected, game, new AssetStore()));
        using PortalRenderer renderer = PortalRenderer.Create(game, start, new TextureStore(), Width, Height);
        using PortalRenderer fresh = PortalRenderer.Create(game, expected, new TextureStore(), Width, Height);

        uint[] before = Draw(renderer, session, mirrored);
        change(session);
        uint[] after = Draw(renderer, session, mirrored);

        Assert.False(before.AsSpan().SequenceEqual(after), $"{label}: the change does not show");
        Assert.True(after.AsSpan().SequenceEqual(Draw(fresh, loaded, mirrored)), $"{label}: does not look like it was loaded that way");
    }

    [Theory]
    [MemberData(nameof(SectorCases))]
    public void DrawFrame_ChangedSector_LooksLikeALoadedOne(string field, bool sloped, bool mirrored)
    {
        MapData map = CreateMap();
        SectorState[] states = [.. map.InitialSectors.Select(state => sloped
            ? state with { FloorSlope = 0.1f, CeilingSlope = -0.1f, FloorRotation = 0.3f, CeilingRotation = 0.3f, Settings = AllSettings }
            : state with { FloorSlope = 0.05f, CeilingSlope = -0.05f, FloorRotation = 0.3f, CeilingRotation = 0.3f })];

        foreach (GameResourceType game in (GameResourceType[])[GameResourceType.Doom, GameResourceType.DukeNukem])
        {
            for (int sector = 0; sector < states.Length; sector++)
            {
                int stateId = map.Sectors[sector].StateId;
                SectorState[] changed = [.. states];
                changed[stateId] = SectorChanges[field](changed[stateId]);

                AssertLooksLoaded(With(map, states), With(map, changed),
                    session => session.World.SetSector(stateId, changed[stateId]), game, mirrored, $"{game} sector {sector}");
            }
        }
    }

    [Fact]
    public void SectorChanges_CoverEveryValueOfASector()
    {
        Assert.Equal(typeof(SectorState).GetProperties().Select(static p => p.Name).Order(), SectorChanges.Keys.Order());
    }

    // in the east room when looking directly, and behind the player when looking at the mirror
    private static SpriteState Sprite(int id, float side, bool mirrored, string texture = "sprite") =>
        TestSprites.Basic(new Vector2(mirrored ? 200 : 300, 120 + side), id, sector: mirrored ? 0 : 1, halfWidth: 32,
            texture: Pattern(texture, texture == "sprite" ? 23u : 29u).Build());

    [Theory]
    [InlineData("moved", false)]
    [InlineData("moved", true)]
    [InlineData("raised", false)]
    [InlineData("raised", true)]
    [InlineData("hidden", false)]
    [InlineData("hidden", true)]
    [InlineData("removed", false)]
    [InlineData("removed", true)]
    [InlineData("spawned", false)]
    [InlineData("spawned", true)]
    [InlineData("replaced", false)]
    [InlineData("replaced", true)]
    [InlineData("other look", false)]
    [InlineData("other look", true)]
    public void DrawFrame_ChangedSprite_LooksLikeALoadedOne(string change, bool mirrored)
    {
        SpriteState start = Sprite(1, 0f, mirrored);
        SpriteState second = Sprite(2, 20f, mirrored, "second");

        (SpriteState[] expected, Action<GameSession> apply) = change switch
        {
            "moved" => Set(start with { Location = start.Location + new Vector2(10f, -30f) }),
            "raised" => Set(start with { Height = 12.5f }),
            "hidden" => ([], session => session.World.SetSprite(0, start with { Visible = false })),
            "removed" => ([], session => session.World.Remove(0)),
            "spawned" => ([start, second], session => session.World.Spawn(in second)),
            "replaced" => ([second], session => { session.World.Remove(0); _ = session.World.Spawn(in second); }),
            _ => Set(start with { Sprite = second.Sprite, Location = second.Location })
        };

        MapData map = CreateMap();

        foreach (GameResourceType game in (GameResourceType[])[GameResourceType.Doom, GameResourceType.DukeNukem])
        {
            AssertLooksLoaded(With(map, sprites: [start]), With(map, sprites: expected), apply, game, mirrored, game.ToString());
        }

        static (SpriteState[], Action<GameSession>) Set(SpriteState state) => ([state], session => session.World.SetSprite(0, in state));
    }
}
