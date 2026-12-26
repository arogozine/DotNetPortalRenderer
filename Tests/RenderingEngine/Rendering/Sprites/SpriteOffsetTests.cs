using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine;
using RenderingEngine.Loading;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Sprites;
using RenderingEngine.Rendering.Textures;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
// Build moves a sprite's image by the offsets of the sprite plus those of its tile, here (1 + 2, 4 + 1) texels at scale 2
public unsafe class SpriteOffsetTests
{
    private const int Width = 640;
    private const int Height = 400;
    private const float OffsetX = 6f;
    private const float OffsetY = 10f;
    private static readonly Vector2 Location = new(200, 128);

    private static TextureInfoBuilder Tile(bool offsets, TextureRenderingOptions options)
    {
        var palettes = new PaletteTable();
        palettes.AddPalette(0, [new BGRA(0xFFFF0000)]);

        return new TextureInfoBuilder
        {
            Texture = new BuildTexture("solid", 16, 16, new byte[256], palettes)
            {
                LeftOffset = (short)(offsets ? 2 : 0),
                TopOffset = (short)(offsets ? 1 : 0)
            },
            XOffset = offsets ? 1 : 0,
            YOffset = offsets ? 4 : 0,
            XScale = 2f,
            YScale = 2f,
            Alpha = 1f,
            Palette = 0,
            RenderingOptions = options
        };
    }

    // required members rule out a new() constraint
    private static SpriteDefinition Build<T>(bool offsets, float angle, TextureRenderingOptions options) where T : SpriteBuilder
    {
        T builder = Activator.CreateInstance<T>();
        builder.Id = 1;
        builder.Location = Location;
        builder.Angle = angle;
        builder.Height = 0f;
        builder.Texture = Tile(offsets, options);

        return builder.Build();
    }

    [Theory]
    [InlineData(0f, TextureRenderingOptions.None, -10f, -6f)]
    [InlineData(0f, TextureRenderingOptions.FlipX, -10f, 6f)]
    [InlineData(0f, TextureRenderingOptions.FlipY, 10f, -6f)]
    [InlineData(MathF.PI / 2, TextureRenderingOptions.None, -6f, 10f)]
    public void Build_FloorSpriteWithOffsets_MovesItsCorners(float angle, TextureRenderingOptions options, float x, float y)
    {
        var plain = (FloorSprite)Build<FloorSpriteBuilder>(false, angle, options);
        var moved = (FloorSprite)Build<FloorSpriteBuilder>(true, angle, options);

        AssertMoved(new Vector2(x, y), plain.PointA, moved.PointA);
        AssertMoved(new Vector2(x, y), plain.PointD, moved.PointD);
        Assert.Equal(plain.Location, moved.Location);
    }

    [Theory]
    [InlineData(TextureRenderingOptions.None, OffsetX, OffsetY)]
    [InlineData(TextureRenderingOptions.FlipX, -OffsetX, OffsetY)]
    [InlineData(TextureRenderingOptions.FlipY, OffsetX, -OffsetY)]
    public void Build_WallSpriteWithOffsets_MovesItsEndsAndHeight(TextureRenderingOptions options, float along, float up)
    {
        SpriteDefinition plain = Build<WallSpriteBuilder>(false, 0f, options);
        SpriteDefinition moved = Build<WallSpriteBuilder>(true, 0f, options);

        AssertMoved(new Vector2(0, along), plain.PointA, moved.PointA);
        AssertMoved(new Vector2(0, along), plain.PointB, moved.PointB);
        Assert.Equal(up, moved.Height - plain.Height);
    }

    // the player looks along +X, so a positive offset moves the image left and up
    [Theory]
    [InlineData(TextureRenderingOptions.None, -OffsetX)]
    [InlineData(TextureRenderingOptions.FlipX, OffsetX)]
    public void DrawSprite_FaceSpriteWithOffsets_MovesItsImage(TextureRenderingOptions options, float right)
    {
        (int plainX, int plainY) = TopLeft(Render(false, options));
        (int movedX, int movedY) = TopLeft(Render(true, options));
        float depth = Location.X - 64;

        Assert.InRange(movedX - plainX - (right * Width * EngineConstants.HeightToWidthRatio / depth), -1.5f, 1.5f);
        Assert.InRange(movedY - plainY + (OffsetY * Height / depth), -1.5f, 1.5f);
    }

    [Fact]
    public void Place_FaceSpriteInAMirror_MirrorsItsOffset()
    {
        var spriteFrames = new SpriteFrameBuffer();
        var transform = new SpriteTransform(spriteFrames);
        PlayerFrame player = WallTestFactory.CreatePlayer();
        RenderableSprite sprite = GameRenderStateLoader.ParseSprite(Build<SpriteBuilder>(true, 0f, TextureRenderingOptions.None), 0);
        var mirror = new MirrorView(1, null, MirrorView.CreateReflection(new Vector2(300, 0), new Vector2(300, 5), Matrix3x2.Identity));

        float direct = Offset(transform.Place(sprite, new SpriteCamera(player, null)));
        float mirrored = Offset(transform.Place(sprite, new SpriteCamera(player, mirror)));

        Assert.Equal(-OffsetX, direct, 3);
        Assert.Equal(OffsetX, mirrored, 3);

        float Offset(RenderableSprite placed)
        {
            ref SpriteFrame frame = ref spriteFrames.For(placed);
            return ((frame.R1.X + frame.R2.X) / 2) - frame.Rotated.X;
        }
    }

    private static uint[] Render(bool offsets, TextureRenderingOptions options)
    {
        SpriteDefinition definition = Build<SpriteBuilder>(offsets, 0f, options);
        AssetStore assets = Assets();
        assets.Add("solid", definition.Texture.Texture);

        using var renderer = new DoomRenderer(Width, Height, assets, new TextureStore())
        {
            Sprites = [GameRenderStateLoader.ParseSprite(definition, 0)],
            Sectors = Room(512)
        };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64, Y = Location.Y, Z = 41f };

        return new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();
    }

    // the first column and row the red sprite shows in
    private static (int X, int Y) TopLeft(uint[] frame)
    {
        int[] pixels = [.. Enumerable.Range(0, frame.Length).Where(i => new BGRA(frame[i]) is var p && p.R - p.G > 40)];

        return (pixels.Min(i => i % Width), pixels.Min(i => i / Width));
    }

    private static void AssertMoved(Vector2 expected, Vector2 from, Vector2 to)
    {
        Assert.Equal(expected.X, to.X - from.X, 3);
        Assert.Equal(expected.Y, to.Y - from.Y, 3);
    }
}
