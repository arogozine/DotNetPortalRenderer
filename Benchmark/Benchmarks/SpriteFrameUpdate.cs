using RenderingEngine.Snapshot;
using BenchmarkDotNet.Attributes;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Sprites;
using RenderingEngine.Rendering.Walls;

namespace Benchmark.Benchmarks;

// AI Assisted
// sprite view selection, rotation, plane calculation, filtering, sorting and clipping for one player, and the mirrored pass.
// The sprites surround the player and a solid wall hides those behind it in the right half of the screen.
[MemoryDiagnoser]
public class SpriteFrameUpdate
{
    private const int SpriteCount = 512;

    private SpriteCollector _collector = null!;
    private readonly LayerWalls _layers = new();
    private RenderableSprite[] _sprites = null!;
    private RenderableSector[] _sectors = null!;
    private FrameContext _frame;
    private MirrorView _view = null!;
    private HashSet<int> _viewSectorIds = null!;

    // whether the sprites choose a tile by view angle, as monsters do
    [Params(false, true)]
    public bool Animated { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        FrameResources resources = CalculationResources.Create(640, 400);
        _collector = new SpriteCollector(resources, new SpriteClipper(resources));
        _layers.AddLayer([LayerWall.FromLine(320, 639, new Vector2(-1000, 150), new Vector2(1000, 150), solid: true, viewId: 0)], []);

        var texture = new DoomTexture("SPRITE", 32, 32, new BGRA[32 * 32]);
        _sprites = RenderableMap.CreateSprites(CreateDefinitions(random, texture, Animated));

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

        Eye eye = new() { Sin = 0f, Cos = 1f, X = 0f, Y = 0f, Z = 0f };
        _frame = new FrameContext(in eye, 1, 0f, _sectors, _sprites, _sprites.Length);
        _view = new MirrorView(1, null, MirrorView.CreateReflection(new Vector2(-200, 0), new Vector2(-200, 5), Matrix3x2.Identity));
        _viewSectorIds = [0];
    }

    [Benchmark]
    public int PlayerView()
    {
        _collector.BeginFrame(_layers, _frame.Eye.Yaw);
        return _collector.AddView(in _frame, _viewSectorIds, null).Length;
    }

    [Benchmark]
    public int MirroredView()
    {
        _collector.ResetFrame();
        _collector.BeginFrame(_layers, _frame.Eye.Yaw);
        return _collector.AddView(in _frame, _viewSectorIds, _view).Length;
    }

    private static SpriteDefinition[] CreateDefinitions(Random random, DoomTexture texture, bool animated)
    {
        var definitions = new SpriteDefinition[SpriteCount];

        // eight views of one animation frame, all with the same tile
        GameSpriteAnimation? animation = animated
            ? new GameSpriteAnimation
            {
                AnimationToAngleToTexture = [[.. Enumerable.Range(0, 8).Select(i => new TextureAngle(i * MathF.Tau / 8, texture, false))]],
                FrameSeconds = 1f
            }
            : null;

        for (int i = 0; i < SpriteCount; i++)
        {
            var location = new Vector2(random.NextSingle() * 600 - 300, random.NextSingle() * 600 - 300);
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
                0 => new SpriteDefinition { Id = i, SectorId = 0, Location = location, Angle = 0f, Height = 0f, Texture = info, Facing = 0f, AnimationAngle = animation },
                1 => new WallSprite { Id = i, SectorId = 0, Location = location, Angle = 0f, Height = 0f, Texture = info, Facing = 0f, PointA = location - new Vector2(16, 0), PointB = location + new Vector2(16, 0), TwoSided = true },
                _ => new FloorSprite { Id = i, SectorId = 0, Location = location, Angle = 0f, Height = 0f, Texture = info, Facing = 0f, PointA = location + new Vector2(-16, -16), PointB = location + new Vector2(16, -16), PointC = location + new Vector2(16, 16), PointD = location + new Vector2(-16, 16), OneSided = false, VisibleFromBelow = true },
            };
        }

        return definitions;
    }
}
