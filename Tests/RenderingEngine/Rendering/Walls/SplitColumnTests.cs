using System.Numerics;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Tooling;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Skybox;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

/// <summary>
/// A wall or a sky drawn in two parts must give the same values as in one, wherever it is split.
/// AI Assisted
/// </summary>
public unsafe class SplitColumnTests
{
    private const int Width = 640;
    private const int Height = 400;
    private const int Left = 37;
    private const int Right = 599;

    // on and off multiples of the vector width, and close to either end
    public static TheoryData<int> Splits() => [40, 48, 64, 101, 203, 320, 597];

    [Theory]
    [MemberData(nameof(Splits))]
    public void ClaimedWallEdges_DoNotDependOnWhereTheyStart(int split)
    {
        AssertSameWhenSplit(split, ClaimEdges(sloped: false));
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void ClaimedSlopedPortalEdges_DoNotDependOnWhereTheyStart(int split)
    {
        AssertSameWhenSplit(split, ClaimEdges(sloped: true));
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void UpperTexture_DoesNotDependOnWhereItStarts(int split)
    {
        GameTextureInfo texture = Texture(64, 128);

        AssertSameWhenSplit(split, (scene, from, to) =>
        {
            scene.Math.CalculateUpperTextureYIncrement(scene.Fragment(from, to), texture, scene.State, scene.Columns.Rows.TopPtr);
        });
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void LowerTexture_DoesNotDependOnWhereItStarts(int split)
    {
        AssertLowerTextureSameWhenSplit(split, TextureRenderingOptions.None);
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void LowerTextureFromLower_DoesNotDependOnWhereItStarts(int split)
    {
        AssertLowerTextureSameWhenSplit(split, TextureRenderingOptions.FromLower);
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void Distances_DoNotDependOnWhereTheyStart(int split)
    {
        AssertSameWhenSplit(split, static (scene, from, to) => scene.Math.CalculateDistance(scene.Fragment(from, to)));
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void TextureColumns_DoNotDependOnWhereTheyStart(int split)
    {
        foreach (int textureWidth in new[] { 64, 48 })
        {
            GameTextureInfo texture = Texture(textureWidth, 128);

            AssertSameWhenSplit(split, (scene, from, to) =>
                scene.Math.CalculateTextureDistanceAndXPosition(scene.Fragment(from, to), texture));

            AssertSameWhenSplit(split, (scene, from, to) =>
            {
                RenderablePortalWall fragment = scene.Fragment(from, to);
                scene.Math.CalculateDistance(fragment);
                scene.Math.CalculateTextureXPositionFromDistance(fragment, texture);
            });
        }
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void DoomTransparentWall_DoesNotDependOnWhereItStarts(int split)
    {
        AssertTransparentWallSameWhenSplit(split, static resources => new DoomRules(resources));
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void BuildTransparentWall_DoesNotDependOnWhereItStarts(int split)
    {
        AssertTransparentWallSameWhenSplit(split, static resources => new BuildRules(resources));
    }

    [Theory]
    [MemberData(nameof(Splits))]
    public void Sky_DoesNotDependOnWhereItStarts(int split)
    {
        // texture rows per screen row that are not exact in a float, so that adding them up would drift
        foreach ((int textureWidth, int textureHeight) in new[] { (256, 128), (240, 200), (64, 240) })
        {
            uint[] whole = DrawSky(textureWidth, textureHeight, [(Left, Right)]);
            uint[] parts = DrawSky(textureWidth, textureHeight, [(Left, split - 1), (split, Right)]);

            Assert.Equal(whole, parts);
        }
    }

    private static uint[] DrawSky(int textureWidth, int textureHeight, (int From, int To)[] ranges)
    {
        uint[] screen = new uint[Width * Height];
        uint[] texture = new uint[textureWidth * textureHeight];
        float[] angles = new float[Width];
        int[] from = new int[Width];
        int[] to = new int[Width];
        int[] ceilingStart = new int[Width];
        int[] floorEnd = new int[Width];
        ushort[] runs = new ushort[Width];

        for (int i = 0; i < texture.Length; i++)
        {
            texture[i] = (uint)i + 1;
        }

        for (int x = 0; x < Width; x++)
        {
            angles[x] = MathF.Atan(-1f + 2f * x / Width);
            // the edges move slowly, so that groups of columns share rows and keep some of their own
            from[x] = 3 + x % 23;
            to[x] = Height - 5 - x % 31;
            floorEnd[x] = Height;
        }

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (float* anglesPtr = angles)
        fixed (int* fromPtr = from)
        fixed (int* toPtr = to)
        fixed (int* ceilingStartPtr = ceilingStart)
        fixed (int* floorEndPtr = floorEnd)
        fixed (ushort* runsPtr = runs)
        {
            foreach ((int rangeFrom, int rangeTo) in ranges)
            {
                int length = rangeTo - rangeFrom + 1;
                new Span<ushort>(runsPtr, length).Fill((ushort)length);
                _ = RepeatedValues.PopulateRepeatedValuesInPlace(new Span<ushort>(runsPtr, length));

                if (BitOperations.IsPow2(textureWidth))
                {
                    SkyboxPass.RenderSkybox<PowerOfTwoWrap>(0.1f, 4, runsPtr, anglesPtr, screenPtr, texturePtr, rangeFrom, rangeTo,
                        fromPtr, toPtr, ceilingStartPtr, floorEndPtr, Width, textureWidth, (float)textureHeight / Height);
                }
                else
                {
                    SkyboxPass.RenderSkybox<ModuloWrap>(0.1f, 4, runsPtr, anglesPtr, screenPtr, texturePtr, rangeFrom, rangeTo,
                        fromPtr, toPtr, ceilingStartPtr, floorEndPtr, Width, textureWidth, (float)textureHeight / Height);
                }
            }
        }

        return screen;
    }

    private static GameTextureInfo Texture(int width, int height, TextureRenderingOptions options = TextureRenderingOptions.None)
    {
        var texture = RenderTestHelpers.Solid(default);
        texture.Texture = new DoomTexture("split", width, height, new BGRA[width * height]);
        texture.XScale = 0.9f;
        texture.YScale = 0.011f;
        texture.YOffset = 5;
        texture.RenderingOptions = options;

        return texture.Build();
    }

    private static Action<Scene, int, int> ClaimEdges(bool sloped) => (scene, from, to) =>
    {
        if (sloped)
        {
            scene.Slope();
        }

        RenderablePortalWall range = new();
        range.Initialize(scene.Wall, from, to, 0, default);
        NeighborsToRender entry = new();
        entry.Initialize(ArraySegment<MapWall>.Empty, range, scene.Sector);

        _ = new ColumnClaimPass(scene.Resources).CalculateSectorWindow(scene.Frame, entry, scene.Sector,
            [], new DynamicObjectPool<RenderablePortalWall>(static w => w.Reset()), [scene.Wall]);
    };

    private static void AssertLowerTextureSameWhenSplit(int split, TextureRenderingOptions options)
    {
        GameTextureInfo texture = Texture(64, 128, options);

        AssertSameWhenSplit(split, (scene, from, to) =>
            scene.Math.CalculateLowerTextureYIncrement(scene.Fragment(from, to), texture, scene.Frame.Sectors));
    }

    private static void AssertTransparentWallSameWhenSplit(int split, Func<FrameResources, GameRules> createRules)
    {
        AssertSameWhenSplit(split, (scene, from, to) =>
        {
            LayerWindow window = scene.SpriteCache.LayerWindow(0, Width);
            window.Top.Clear();
            window.Bottom.Fill(Height);
            window = scene.SpriteCache.LayerWindow(1, Width);
            window.Top.Clear();
            window.Bottom.Fill(Height);

            ushort[] runs = new ushort[Width];

            fixed (ushort* runsPtr = runs)
            {
                _ = createRules(scene.Resources).CalculateTransparentWall(scene.Frame,
                    new TransparentWall(scene.Wall, 0, from, to, from - Left), runsPtr);
            }
        });
    }

    /// <summary>runs <paramref name="draw"/> over the wall's columns at once and in two parts, and compares what it left</summary>
    private static void AssertSameWhenSplit(int split, Action<Scene, int, int> draw)
    {
        using var whole = new Scene();
        draw(whole, Left, Right);

        using var parts = new Scene();
        draw(parts, Left, split - 1);
        draw(parts, split, Right);

        foreach ((string name, int[] expected, int[] actual) in whole.Buffers().Zip(parts.Buffers(), static (a, b) => (a.Name, a.Values, b.Values)))
        {
            for (int x = Left; x <= Right; x++)
            {
                Assert.True(expected[x] == actual[x], $"{name} at column {x}: {expected[x]} drawn whole, {actual[x]} split at {split}");
            }
        }
    }

    // a portal seen at an angle, whose edges move by fractions of a row per column
    private sealed class Scene : IDisposable
    {
        public ColumnBuffers Columns { get; } = new(Width);
        public DynamicAlignedMemoryPool SpriteCache { get; } = DynamicAlignedMemoryPool.GeneratePool(Width * 2, (int)SpriteCachePoolBucket.WindowBottom + 1);
        public WallFrameBuffer WallFrames { get; } = new();
        public MapWall Wall { get; }
        public MapSector Sector { get; }
        private readonly MapSector _neighbor;
        private SectorState _state;
        private SectorState _neighborState;

        public Scene()
        {
            GameTextureInfo middle = Texture(64, 128);
            Wall = new MapWall
            {
                Id = 0, Index = 0, PointA = new Vector2(-90f, 110f), PointB = new Vector2(130f, 307f), Neighbor = 1,
                UpperTexture = null, MiddleTexture = middle, LowerTexture = null, IsMirror = false
            };
            Sector = WallTestFactory.CreateSector(0, Wall);
            _neighbor = WallTestFactory.CreateSector(1);
            _state = TestSectors.Flat with { CeilingTexture = middle, FloorTexture = middle };
            _neighborState = _state with { Floor = 23f, Ceiling = 101f };

            ref WallFrame frame = ref WallFrames.For(Wall);
            frame.R1 = frame.C1 = Wall.PointA;
            frame.R2 = frame.C2 = Wall.PointB;
            frame.NeighborSlopeRef1 = new Vector2(0f, 100f);
            frame.NeighborSlopeRef2 = new Vector2(70f, 210f);
            frame.Length = Vector2.Distance(Wall.PointA, Wall.PointB);
            (frame.XLeft, frame.XRight) = (Left, Right);
            (frame.YLeftCeil, frame.YRightCeil) = (13, 171);
            (frame.YLeftFloor, frame.YRightFloor) = (391, 229);
            (frame.YLeftCeilSloped, frame.YRightCeilSloped) = (21, 158);
            (frame.YLeftFloorSloped, frame.YRightFloorSloped) = (383, 240);

            Columns.Reset(Height);

            for (int x = 0; x < Width; x++)
            {
                Columns.Window.CeilingStart[x] = x % 97;
                Columns.Rows.Top[x] = 30 + x % 71;
                Columns.Rows.PortalBottom[x] = 260 + x % 53;
                Columns.Rows.OpeningBottom[x] = 250 + x % 41;
            }
        }

        public void Slope()
        {
            _state = _state with { Settings = MapSectorSettings.SlopeFloor, FloorSlope = 0.1f };
            _neighborState = _neighborState with { Settings = MapSectorSettings.SlopeCeiling, CeilingSlope = -0.07f };
        }

        public SectorState State => _state;

        public FrameContext Frame =>
            RenderTestHelpers.FrameOf(WallTestFactory.CreatePlayer(), TestSectors.Table((Sector, _state), (_neighbor, _neighborState)));

        public FrameResources Resources => new()
        {
            PixelWidth = Width,
            PixelHeight = Height,
            Buffer = null,
            Columns = Columns,
            ColumnAngles = null,
            RowDistances = null,
            SpriteCacheMemoryPool = SpriteCache,
            WallFrames = WallFrames,
            SpriteFrames = null!,
            Textures = null!
        };

        public WallColumnMath Math => new(Resources);

        public RenderablePortalWall Fragment(int from, int to)
        {
            RenderablePortalWall fragment = new();
            fragment.Initialize(Wall, from, to, from - Left, default);
            return fragment;
        }

        public (string Name, int[] Values)[] Buffers()
        {
            WallRows rows = Columns.Rows;
            TexelColumns texels = Columns.Texels;

            return
            [
                ("status", Columns.Window.Status.ToArray().Select(static s => (int)s).ToArray()),
                ("top", rows.Top.ToArray()),
                ("bottom", rows.Bottom.ToArray()),
                ("portal top", rows.PortalTop.ToArray()),
                ("portal bottom", rows.PortalBottom.ToArray()),
                ("opening bottom", rows.OpeningBottom.ToArray()),
                ("texel x", Read(texels.TexelXPtr)),
                ("texel y", Read(texels.TexelYPtr)),
                ("texel y step", Read(texels.TexelYStepPtr)),
                ("span top", Read(texels.SpanTopPtr)),
                ("span bottom", Read(texels.SpanBottomPtr)),
                ("distance", Read((int*)Columns.DistancePtr))
            ];

            static int[] Read(int* ptr) => new ReadOnlySpan<int>(ptr, Width).ToArray();
        }

        public void Dispose()
        {
            Columns.Dispose();
            SpriteCache.Dispose();
        }
    }
}
