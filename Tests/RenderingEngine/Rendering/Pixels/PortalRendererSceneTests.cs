using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using System.Numerics;
using System.Runtime.Intrinsics;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Loading.Common;
using RenderingEngine;
using RenderingEngine.Snapshot;
using RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Rendering.Pixels;

/// <summary>
/// Stored output of whole frames, for the flats, sprites and skies, whose renderers have no entry point of their own
/// that outlives a change of their signatures.
/// AI Assisted
/// </summary>
public unsafe class PortalRendererSceneTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const int AngleSteps = 8;

    private const MapSectorSettings Sloped = MapSectorSettings.SlopeFloor | MapSectorSettings.SlopeCeiling;
    private const MapSectorSettings Rotated = MapSectorSettings.RotateFloor | MapSectorSettings.RotateCeiling;

    private static readonly Dictionary<string, Func<Scene>> Scenes = new()
    {
        ["flat"] = static () => new Scene(),
        ["flat_offset"] = static () => new Scene { Sector = static s => Flats(s, t => { t.XOffset = 13; t.YOffset = 29; }) },
        ["flat_flipx"] = static () => new Scene { Sector = static s => Flats(s, static t => t.RenderingOptions = TextureRenderingOptions.FlipX) },
        ["flat_flipy"] = static () => new Scene { Sector = static s => Flats(s, static t => t.RenderingOptions = TextureRenderingOptions.FlipY) },
        ["flat_swap"] = static () => new Scene
        {
            TextureWidth = 32,
            Sector = static s => Flats(s, static t => { t.RenderingOptions = TextureRenderingOptions.SwapXY; t.XOffset = 5; })
        },
        ["flat_double"] = static () => new Scene { Build = true, Sector = static s => Flats(s, static t => { t.XScale = 2; t.YScale = 2; }) },
        ["flat_panned"] = static () => new Scene { Build = true, Sector = static s => Flats(s, static t => { t.XPanning = 37; t.YPanning = 91; }) },
        ["flat_non_pow"] = static () => new Scene { TextureWidth = 48, TextureHeight = 40 },
        ["flat_rotated"] = static () => new Scene { Sector = static s => Rotate(s) },
        ["flat_sloped"] = static () => new Scene { Build = true, Sector = static s => Slope(s) },
        ["flat_sloped_rotated"] = static () => new Scene { Build = true, Sector = static s => Rotate(Slope(s)) },
        ["flat_mirrored"] = static () => new Scene { Mirror = true },
        ["flat_mirrored_rotated"] = static () => new Scene { Mirror = true, Sector = static s => Rotate(s) },
        ["flat_mirrored_sloped"] = static () => new Scene { Build = true, Mirror = true, Sector = static s => Slope(s) },

        ["floor_sprite"] = static () => new Scene { Sprites = [FloorSprite(0.7f)] },
        ["floor_sprite_translucent"] = static () => new Scene { Sprites = [FloorSprite(2.1f, translucent: true)] },
        ["floor_sprite_non_pow"] = static () => new Scene { Sprites = [FloorSprite(4f, width: 44, height: 28)] },
        ["floor_sprite_flipped"] = static () => new Scene { Sprites = [FloorSprite(1f, options: TextureRenderingOptions.FlipX)] },
        ["floor_sprite_overhead"] = static () => new Scene { Build = true, Sprites = [FloorSprite(0.3f, z: 100f)] },
        ["floor_sprite_mirrored"] = static () => new Scene { Mirror = true, Sprites = [FloorSprite(0.7f)] },

        ["face_sprite"] = static () => new Scene { Sprites = FaceSprites(translucent: false, height: 64) },
        ["face_sprite_non_pow"] = static () => new Scene { Sprites = FaceSprites(translucent: false, height: 56) },
        ["face_sprite_translucent"] = static () => new Scene { Sprites = FaceSprites(translucent: true, height: 64) },
        ["wall_sprite"] = static () => new Scene { Build = true, Sprites = [WallSprite(translucent: false, height: 64)] },
        ["wall_sprite_translucent"] = static () => new Scene { Build = true, Sprites = [WallSprite(translucent: true, height: 56)] },

        ["sky_pow"] = static () => new Scene { Sector = static s => Sky(s, 128, 64) },
        ["sky_non_pow"] = static () => new Scene { Sector = static s => Sky(s, 120, 56) },
        ["sky_non_pow_width"] = static () => new Scene { Sector = static s => Sky(s, 120, 64) },
        ["sky_build"] = static () => new Scene { Build = true, Sector = static s => Sky(s, 128, 64) },
        ["sky_build_non_pow"] = static () => new Scene { Build = true, Sector = static s => Sky(s, 120, 56) }
    };

    public static TheoryData<string> Names() => [.. Scenes.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void DrawFrame_MatchesStoredOutput(string name)
    {
        Scene scene = Scenes[name]();
        MapData map = scene.CreateMap();

        using PortalRenderer renderer = scene.Build
            ? CreateBuildRenderer(Width, Height, map, scene.Sprites)
            : CreateDoomRenderer(Width, Height, map, scene.Sprites);

        // the last eye is level with the floor, which slopes treat on their own
        (float X, float Y, float Z)[] eyes = [(64f, 64f, 41f), (300f, 260f, 90f), (96f, 160f, 0f)];
        var lines = new List<string>();

        for (int eye = 0; eye < eyes.Length; eye++)
        {
            for (int step = 0; step < AngleSteps; step++)
            {
                (float sin, float cos) = MathF.SinCos((MathF.Tau * step / AngleSteps) + 0.1f);
                var player = new Eye
                {
                    Sector = 0, Sin = sin, Cos = cos, X = eyes[eye].X, Y = eyes[eye].Y, Z = eyes[eye].Z,
                    Angle = (MathF.Tau * step / AngleSteps) + 0.1f
                };

                new Span<uint>(renderer.Buffer, Width * Height).Clear();
                var frame = new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height);

                lines.Add($"eye={eye} angle={step} {GoldenFile.Hash(frame)}");
            }
        }

        GoldenFile.Verify($"scene_{name}.{SimdLevel}", lines);
    }

    // wrapping 120 columns as if they were 128 with a mask of 119 never reaches a column that has bit 8 set
    [Fact]
    public void DrawFrame_SkyWidthNotPowerOfTwo_SamplesEveryColumn()
    {
        uint[] plain = DrawSky(static _ => false);
        uint[] marked = DrawSky(static column => (column & 8) != 0);

        Assert.NotEqual(plain, marked);

        static uint[] DrawSky(Func<int, bool> isMarked)
        {
            const int width = 120, height = 64;
            var texels = new BGRA[width * height];

            for (int i = 0; i < texels.Length; i++)
            {
                texels[i] = isMarked(i % width) ? new BGRA(0, 0, 255) : new BGRA(0, 255, 0);
            }

            var scene = new Scene
            {
                Sector = sector =>
                {
                    TextureInfoBuilder sky = Solid(default);
                    sky.Texture = new DoomTexture("sky", width, height, texels);
                    sky.RenderingOptions = TextureRenderingOptions.Skybox;
                    sector.CeilingTexture = sky;
                    return sector;
                }
            };

            using PortalRenderer renderer = CreateDoomRenderer(Width, Height, scene.CreateMap(), scene.Sprites);
            var player = new Eye { Sector = 0, Sin = 0f, Cos = 1f, X = 64f, Y = 64f, Z = 41f, Angle = 0f };

            return new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();
        }
    }

    // looking from between the sprite and the mirror, only the reflection shows. Read at the sprite's own place,
    // the texels fall outside the texture and clamp to its border
    [Fact]
    public void DrawFrame_MirroredFloorSprite_ShowsTheInsideOfItsTexture()
    {
        const int size = 64, border = 4;
        var texels = new BGRA[size * size];

        for (int i = 0; i < texels.Length; i++)
        {
            (int x, int y) = (i % size, i / size);
            bool edge = x < border || y < border || x >= size - border || y >= size - border;
            texels[i] = edge ? new BGRA(0, 0, 255) : new BGRA(0, 255, 0);
        }

        TextureInfoBuilder texture = Solid(default);
        texture.Texture = new DoomTexture("framed", size, size, texels);

        var scene = new Scene
        {
            Mirror = true,
            Sprites =
            [
                new FloorSpriteBuilder
                {
                    Id = 1, SectorId = 0, Location = new Vector2(190, 140), Angle = 0.7f, Height = 0f,
                    VisibleFromBelow = false, Texture = texture
                }.Build()
            ]
        };

        using PortalRenderer renderer = CreateDoomRenderer(Width, Height, scene.CreateMap(), scene.Sprites);
        var player = new Eye { Sector = 0, Sin = 0f, Cos = 1f, X = 300f, Y = 140f, Z = 41f, Angle = 0f };
        uint[] frame = new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();

        int inside = frame.Count(static p => (p & 0x00FF00FF) == 0 && (p & 0x0000FF00) != 0);
        int edges = frame.Count(static p => (p & 0x0000FFFF) == 0 && (p & 0x00FF0000) != 0);

        Assert.True(inside > edges, $"inside {inside}, border {edges}");
    }

    // float rounding differs between instruction sets, which moves a few texels in a frame
    private static string SimdLevel => Vector256.IsHardwareAccelerated ? "v256" : Vector128.IsHardwareAccelerated ? "v128" : "scalar";

    private sealed class Scene
    {
        public bool Build { get; init; }
        public bool Mirror { get; init; }
        public int TextureWidth { get; init; } = 64;
        public int TextureHeight { get; init; } = 64;
        public Func<SectorBuilder, SectorBuilder> Sector { get; init; } = static s => s;
        public SpriteState[] Sprites { get; init; } = [];

        public MapData CreateMap()
        {
            SectorBuilder sector = Polygon(0, new(384, 320), new(384, 0), new(0, 0), new(0, 256));
            sector.FloorTexture = Pattern("floor", TextureWidth, TextureHeight, 1);
            sector.CeilingTexture = Pattern("ceiling", TextureWidth, TextureHeight, 2);

            for (int i = 0; i < sector.Walls.Count; i++)
            {
                sector.Walls[i].MiddleTexture = Pattern($"wall{i}", 64, 64, 3 + i);
            }

            if (Mirror)
            {
                LineBuilder mirror = sector.Walls[0];
                mirror.IsMirror = true;
                mirror.SectorTo = 0;
                mirror.MiddleTexture = null;
            }

            return Map(Sector(sector));
        }
    }

    // blocks of random colours, so a texel drawn in the wrong place shows. Some are see-through when asked.
    private static TextureInfoBuilder Pattern(string name, int width, int height, int seed, bool seeThrough = false)
    {
        var random = new Random(seed);
        var blocks = new BGRA[((width + 3) / 4) * ((height + 3) / 4)];

        for (int i = 0; i < blocks.Length; i++)
        {
            blocks[i] = seeThrough && random.Next(4) == 0
                ? default
                : new BGRA((byte)random.Next(30, 256), (byte)random.Next(30, 256), (byte)random.Next(30, 256));
        }

        var texels = new BGRA[width * height];

        for (int i = 0; i < texels.Length; i++)
        {
            texels[i] = blocks[(i / width / 4 * ((width + 3) / 4)) + (i % width / 4)];
        }

        TextureInfoBuilder texture = Solid(default);
        texture.Texture = new DoomTexture(name, width, height, texels);
        return texture;
    }

    private static SectorBuilder Flats(SectorBuilder sector, Action<TextureInfoBuilder> change)
    {
        change(sector.FloorTexture);
        change(sector.CeilingTexture);
        return sector;
    }

    private static SectorBuilder Rotate(SectorBuilder sector)
    {
        sector.Settings |= Rotated;
        sector.RotationFloor = 0.6f;
        sector.RotationCeiling = -1.1f;
        return sector;
    }

    private static SectorBuilder Slope(SectorBuilder sector)
    {
        sector.Settings |= Sloped;
        sector.FloorSlope = 0.12f;
        sector.CeilingSlope = -0.08f;
        return sector;
    }

    private static SectorBuilder Sky(SectorBuilder sector, int width, int height)
    {
        TextureInfoBuilder ceiling = Pattern("sky", width, height, 11);
        ceiling.RenderingOptions = TextureRenderingOptions.Skybox;
        sector.CeilingTexture = ceiling;

        TextureInfoBuilder floor = Pattern("pit", width, height, 12);
        floor.RenderingOptions = TextureRenderingOptions.Skybox;
        sector.FloorTexture = floor;

        TextureInfoBuilder wall = Pattern("horizon", width, height, 13);
        wall.RenderingOptions = TextureRenderingOptions.Skybox;
        sector.Walls[1].MiddleTexture = wall;

        return sector;
    }

    private static TextureInfoBuilder SpriteTexture(string name, int width, int height, bool translucent, TextureRenderingOptions options)
    {
        TextureInfoBuilder texture = Pattern(name, width, height, 21, seeThrough: true);
        texture.XScale = 1.5f;
        texture.YScale = 1.5f;
        texture.RenderingOptions = options;

        if (translucent)
        {
            texture.RenderingOptions |= TextureRenderingOptions.Translucent;
            texture.Alpha = 0.5f;
        }

        return texture;
    }

    private static SpriteState FloorSprite(float angle, float z = 0f, bool translucent = false, int width = 64, int height = 64,
        TextureRenderingOptions options = TextureRenderingOptions.None) => new FloorSpriteBuilder
        {
            Id = 1,
            SectorId = 0,
            Location = new Vector2(190, 140),
            Angle = angle,
            Height = z,
            VisibleFromBelow = z > 0f,
            Texture = SpriteTexture("floorsprite", width, height, translucent, options)
        }.Build();

    private static SpriteState[] FaceSprites(bool translucent, int height)
    {
        Vector2[] places = [new(190, 140), new(120, 120), new(250, 210), new(330, 80)];

        return [.. places.Select((place, i) => new SpriteBuilder
        {
            Id = i + 1,
            SectorId = 0,
            Location = place,
            Angle = 0f,
            Height = 0f,
            Texture = SpriteTexture("facesprite", 48, height, translucent, TextureRenderingOptions.None)
        }.Build())];
    }

    private static SpriteState WallSprite(bool translucent, int height) => new WallSpriteBuilder
    {
        Id = 1,
        SectorId = 0,
        Location = new Vector2(200, 150),
        Angle = 0.8f,
        Height = 8f,
        TwoSided = true,
        Texture = SpriteTexture("wallsprite", 64, height, translucent, TextureRenderingOptions.None)
    }.Build();
}
