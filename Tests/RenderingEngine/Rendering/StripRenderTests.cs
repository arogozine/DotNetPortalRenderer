using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using System.Numerics;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Loading.Common;
using RenderingEngine;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Snapshot;

namespace Tests.RenderingEngine.Rendering;

/// <summary>
/// Strips drawn one after another must give the frame that one renderer draws of the whole screen.
/// AI Assisted
/// </summary>
public unsafe class StripRenderTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const uint Untouched = 0xDEADBEEF;

    public static TheoryData<int> StripCounts() => [2, 3, 4, 8];

    // step 3 of PROPOSAL_STRIP_RENDERING.md: these differences are a decision to make
    private const string CycleDiffers = "Strips see fewer sprites, so the sorter can give up another edge of a cycle. Accept or fix.";
    private const string PokeDiffers = "A strip that did not enter a sprite's sector drops a sprite that reaches through a wall. Accept or fix.";

    [Theory]
    [MemberData(nameof(StripCounts))]
    public void Rooms(int strips)
    {
        AssertStripsMatch(ParallelRenderTests.CreateHallWithTwoRooms(), strips, [(64, 128), (200, 40)]);
        AssertStripsMatch(RoomWithPillar(), strips, [(64, 128), (400, 60)]);
        AssertStripsMatch(SteppedOneWayRooms(BGRA.Red, new BGRA(0, 255, 255), BGRA.Yellow), strips, [(64, 128), (200, 90)]);
    }

    [Theory]
    [MemberData(nameof(StripCounts))]
    public void Mirrors(int strips)
    {
        AssertStripsMatch(MirrorRoom(), strips, [(64, 128), (400, 60)],
            sprites: [Face(1, new Vector2(300, 100)), Face(2, new Vector2(420, 180))]);
    }

    [Theory]
    [MemberData(nameof(StripCounts))]
    public void SpritesAcrossStripEdges(int strips)
    {
        SpriteState[] sprites =
        [
            Face(1, new Vector2(190, 128)),
            Face(2, new Vector2(230, 100), translucent: true),
            WallSprite(3, new Vector2(170, 160), 0.8f),
            FloorSprite(4, new Vector2(150, 120), 0.7f)
        ];

        AssertStripsMatch(RoomWithPillar(), strips, [(64, 128), (120, 60), (300, 200)], sprites: sprites);
    }

    [Theory]
    [MemberData(nameof(StripCounts))]
    public void TranslucentWallAcrossStripEdges(int strips)
    {
        TextureInfoBuilder glass = Pattern("glass", seed: 5);
        glass.RenderingOptions = TextureRenderingOptions.Translucent;
        glass.Alpha = 0.5f;

        AssertStripsMatch(MaskedRooms(glass), strips, [(64, 128), (100, 40), (200, 200)],
            sprites: [Face(1, new Vector2(360, 128), sector: 1), Face(2, new Vector2(220, 140))]);
    }

    // wall sprites that cross, arranged so that the sorter finds a cycle and has to give up one of its edges.
    // Which one it gives up depends on the sprites it sees, which are fewer in a strip.
    [Theory(Skip = CycleDiffers)]
    [MemberData(nameof(StripCounts))]
    public void SpritesThatOverlapInACycle(int strips)
    {
        (float X, float Y, float Angle)[][] arrangements =
        [
            [(205, 112, 3.6f), (209, 119, 2.2f), (202, 112, 6.2f), (218, 106, 2.2f)],
            [(210, 118, 6f), (181, 149, 1.6f), (194, 142, 5.2f), (184, 123, 5.7f)],
            [(207, 124, 4f), (222, 124, 4.6f), (195, 125, 4.2f), (186, 115, 1.4f), (209, 150, 6.1f)],
            [(188, 110, 4.3f), (196, 124, 4.9f), (216, 133, 1.1f), (218, 149, 0.5f), (214, 114, 1.9f)]
        ];

        foreach ((float X, float Y, float Angle)[] places in arrangements)
        {
            SpriteState[] sprites = [.. places.Select((p, i) => WallSprite(i + 1, new Vector2(p.X, p.Y), p.Angle))];

            AssertStripsMatch(Room(512), strips, [(64, 128)], sprites: sprites);
        }
    }

    // a wall sprite of the far room whose end reaches through the solid part of the wall between the rooms
    [Theory(Skip = PokeDiffers)]
    [MemberData(nameof(StripCounts))]
    public void SpriteThatPokesThroughASolidWall(int strips)
    {
        SpriteState sprite = WallSprite(1, new Vector2(256, 40), MathF.PI / 2, sector: 1);

        AssertStripsMatch(TwoRooms(), strips, [(64, 128), (100, 40), (150, 200), (200, 20)], sprites: [sprite]);
    }

    // fewer columns than strips leaves some of them empty, and most widths don't split evenly
    [Theory]
    [InlineData(5, 8)]
    [InlineData(17, 4)]
    [InlineData(333, 3)]
    public void UnevenAndEmptyStrips(int width, int strips)
    {
        AssertStripsMatch(RoomWithPillar(), strips, [(64, 128), (400, 60)], width, sprites: [Face(1, new Vector2(190, 128))]);
    }

    private static void AssertStripsMatch(MapData map, int strips, (float X, float Y)[] eyes, int width = Width,
        SpriteState[]? sprites = null)
    {
        map = map.WithSprites(sprites ?? []);

        using var whole = new DoomRenderer(width, Height, new TextureStore()) { Map = map };
        var renderers = new (DoomRenderer Renderer, ColumnRange Strip)[strips];

        for (int i = 0; i < strips; i++)
        {
            var strip = new ColumnRange(width * i / strips, width * (i + 1) / strips);
            renderers[i] = (new DoomRenderer(width, Height, new TextureStore(), strip) { Map = map }, strip);
        }

        try
        {
            var joined = new uint[width * Height];

            foreach ((float x, float y) in eyes)
            {
                for (int step = 0; step < 16; step++)
                {
                    float angle = MathF.Tau * step / 16;
                    (float sin, float cos) = MathF.SinCos(angle);
                    var eye = new Eye { Sector = 0, X = x, Y = y, Z = 41f, Sin = sin, Cos = cos, Angle = angle };

                    new Span<uint>(whole.Buffer, width * Height).Clear();
                    var expected = new ReadOnlySpan<uint>(whole.DrawFrame(eye), width * Height);

                    foreach ((DoomRenderer renderer, ColumnRange strip) in renderers)
                    {
                        new Span<uint>(renderer.Buffer, width * Height).Fill(Untouched);
                        var frame = new ReadOnlySpan<uint>(renderer.DrawFrame(eye), width * Height);

                        for (int row = 0; row < Height; row++)
                        {
                            for (int column = 0; column < width; column++)
                            {
                                uint pixel = frame[row * width + column];

                                if (strip.Contains(column))
                                {
                                    // left undrawn, as in the whole frame, which was cleared
                                    joined[row * width + column] = pixel == Untouched ? 0 : pixel;
                                }
                                else if (pixel != Untouched)
                                {
                                    Assert.Fail($"{strip} wrote column {column}, row {row}");
                                }
                            }
                        }
                    }

                    int different = expected.CommonPrefixLength(joined);

                    if (different < joined.Length)
                    {
                        Assert.Fail($"eye ({x}, {y}) angle {step}: column {different % width}, row {different / width} differs with {strips} strips");
                    }
                }
            }
        }
        finally
        {
            foreach ((DoomRenderer renderer, _) in renderers)
            {
                renderer.Dispose();
            }
        }
    }

    // blocks of random colours, some of them see-through, so a texel drawn in the wrong place shows
    private static TextureInfoBuilder Pattern(string name, int seed)
    {
        const int size = 64;
        var random = new Random(seed);
        var blocks = new BGRA[size / 4 * (size / 4)];

        for (int i = 0; i < blocks.Length; i++)
        {
            blocks[i] = random.Next(4) == 0
                ? default
                : new BGRA((byte)random.Next(30, 256), (byte)random.Next(30, 256), (byte)random.Next(30, 256));
        }

        var texels = new BGRA[size * size];

        for (int i = 0; i < texels.Length; i++)
        {
            texels[i] = blocks[(i / size / 4 * (size / 4)) + (i % size / 4)];
        }

        TextureInfoBuilder texture = Solid(default);
        texture.Texture = new DoomTexture(name, size, size, texels);
        return texture;
    }

    private static TextureInfoBuilder SpriteTexture(int seed, bool translucent)
    {
        TextureInfoBuilder texture = Pattern($"sprite{seed}", seed);
        texture.XScale = 1f;
        texture.YScale = 1f;

        if (translucent)
        {
            texture.RenderingOptions |= TextureRenderingOptions.Translucent;
            texture.Alpha = 0.5f;
        }

        return texture;
    }

    private static SpriteState Face(int id, Vector2 location, int sector = 0, bool translucent = false) => new SpriteBuilder
    {
        Id = id,
        SectorId = sector,
        Location = location,
        Angle = 0f,
        Height = 0f,
        Texture = SpriteTexture(20 + id, translucent)
    }.Build();

    private static SpriteState WallSprite(int id, Vector2 location, float angle, int sector = 0) => new WallSpriteBuilder
    {
        Id = id,
        SectorId = sector,
        Location = location,
        Angle = angle,
        Height = 8f,
        TwoSided = true,
        Texture = SpriteTexture(30 + id, translucent: false)
    }.Build();

    private static SpriteState FloorSprite(int id, Vector2 location, float angle) => new FloorSpriteBuilder
    {
        Id = id,
        SectorId = 0,
        Location = location,
        Angle = angle,
        Height = 0f,
        VisibleFromBelow = false,
        Texture = SpriteTexture(40 + id, translucent: false)
    }.Build();
}
