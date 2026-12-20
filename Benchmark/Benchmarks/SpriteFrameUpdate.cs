using BenchmarkDotNet.Attributes;
using SoftwareRendererModels;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Sprites;

namespace Benchmark.Benchmarks;

// AI Assisted: sprite rotation, plane calculation, filtering and sorting for one player, and the mirrored pass
[MemoryDiagnoser]
public class SpriteFrameUpdate
{
    private const int SpriteCount = 512;

    private RenderContext _context = null!;
    private SpriteHelper _helper = null!;
    private RenderableSprite[] _sprites = null!;
    private RenderableSector[] _sectors = null!;
    private PlayerFrame _player = null!;
    private MirrorView _view = null!;
    private HashSet<int> _viewSectorIds = null!;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        var assets = new AssetStore();
        _context = new RenderContext();
        _helper = new SpriteHelper(640, 400, assets, _context);

        var texture = new DoomTexture("SPRITE", 32, 32, new BGRA[32 * 32]);
        _sprites = GameRenderStateLoader.ParseSprites(CreateDefinitions(random, texture));

        _sectors = [new RenderableSector
        {
            Definition = new SectorDefinition
            {
                Id = 0,
                Settings = MapSectorSettings.None,
                Floor = 0,
                Ceiling = 128,
                FloorTexture = null!,
                CeilingTexture = null!,
                FloorShade = 0,
                CeilingShade = 0,
            },
            Walls = [],
        }];

        _player = new PlayerFrame { Sin = 0f, Cos = 1f, X = 0f, Y = 0f, Z = 0f };
        _view = new MirrorView(1, null, MirrorView.CreateReflection(new Vector2(-200, 0), new Vector2(-200, 5), Matrix3x2.Identity));
        _viewSectorIds = [0];
    }

    [Benchmark]
    public int GetSpritesForPlayer()
    {
        return _helper.GetSpritesForPlayer(_player, _sprites, _sectors).Length;
    }

    [Benchmark]
    public int GetMirroredSprites()
    {
        _context.Clear();
        return _helper.GetMirroredSprites(_player, _sprites, _sectors, _view, _viewSectorIds).Count;
    }

    private static SpriteDefinition[] CreateDefinitions(Random random, DoomTexture texture)
    {
        var definitions = new SpriteDefinition[SpriteCount];

        for (int i = 0; i < SpriteCount; i++)
        {
            var location = new Vector2(random.NextSingle() * 600 - 300, random.NextSingle() * 550 + 50);
            var info = new GameTextureInfo
            {
                Texture = texture,
                XOffset = 0,
                YOffset = 0,
                Alpha = 1f,
                XScale = null,
                YScale = null,
                Palette = 0,
                RenderingOptions = TextureRenderingOptions.None
            };

            definitions[i] = (i % 3) switch
            {
                0 => new SpriteDefinition { Id = i, SectorId = 0, Location = location, Angle = 0f, Height = 0f, Texture = info, Facing = 0f },
                1 => new WallSprite { Id = i, SectorId = 0, Location = location, Angle = 0f, Height = 0f, Texture = info, Facing = 0f, PointA = location - new Vector2(16, 0), PointB = location + new Vector2(16, 0), TwoSided = true },
                _ => new FloorSprite { Id = i, SectorId = 0, Location = location, Angle = 0f, Height = 0f, Texture = info, Facing = 0f, PointA = location + new Vector2(-16, -16), PointB = location + new Vector2(16, -16), PointC = location + new Vector2(16, 16), PointD = location + new Vector2(-16, 16), OneSided = false, VisibleFromBelow = true },
            };
        }

        return definitions;
    }
}
