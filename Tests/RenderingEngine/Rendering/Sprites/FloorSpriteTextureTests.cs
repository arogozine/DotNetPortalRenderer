using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine;
using RenderingEngine.Loading;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
// where each texel of a floor sprite lands in the map. The player looks along +X, down at the sprite.
public unsafe class FloorSpriteTextureTests
{
    private const int Width = 640;
    private const int Height = 400;
    private const int TileWidth = 12;
    private const int TileHeight = 20;
    private const float TexelSize = 4f;

    private static readonly Vector2 Eye = new(64, 128);
    private const float EyeHeight = 41f;
    private static readonly Vector2 Centre = new(200, 128);

    private static readonly BGRA[] Quadrants = [new(0xFFFF0000), new(0xFFFFFF00), new(0xFF00FFFF), new(0xFFFF00FF)];

    private static BGRA Marker(int column, int row) =>
        Quadrants[(column < TileWidth / 2 ? 0 : 1) + (row < TileHeight / 2 ? 0 : 2)];

    private static RenderableSprite Sprite(float angle, bool flipX)
    {
        var texels = new BGRA[TileWidth * TileHeight];

        for (int i = 0; i < texels.Length; i++)
        {
            texels[i] = Marker(i % TileWidth, i / TileWidth);
        }

        TextureInfoBuilder texture = Solid(default);
        texture.Texture = new DoomTexture("marker", TileWidth, TileHeight, texels);
        texture.XScale = TexelSize;
        texture.YScale = TexelSize;
        texture.RenderingOptions = flipX ? TextureRenderingOptions.FlipX : TextureRenderingOptions.None;

        SpriteDefinition definition = new FloorSpriteBuilder
        {
            Id = 1,
            SectorId = 0,
            Location = Centre,
            Angle = angle,
            Height = 0f,
            Texture = texture
        }.Build();

        return GameRenderStateLoader.ParseSprite(definition, 0);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0f, true)]
    [InlineData(MathF.PI / 2, false)]
    [InlineData(MathF.PI, true)]
    [InlineData(1f, false)]
    [InlineData(4f, true)]
    public void DrawSprite_FloorSprite_PutsEachTexelWhereTheSpriteFaces(float angle, bool flipX)
    {
        using var renderer = new DoomRenderer(Width, Height, Assets(), new TextureStore())
        {
            Sprites = [Sprite(angle, flipX)],
            Sectors = Room(512)
        };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = Eye.X, Y = Eye.Y, Z = EyeHeight };

        uint[] frame = new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();

        // the top of the tile points where the sprite faces
        (float sin, float cos) = MathF.SinCos(angle);
        Vector2 right = new(sin, cos);
        Vector2 down = new(cos, -sin);

        // the texels at the sprite's edges and on both sides of the middle
        foreach (int column in (int[])[0, (TileWidth / 2) - 1, TileWidth / 2, TileWidth - 1])
        {
            foreach (int row in (int[])[0, (TileHeight / 2) - 1, TileHeight / 2, TileHeight - 1])
            {
                Vector2 point = Centre
                    + (right * ((column + 0.5f - (TileWidth / 2f)) * TexelSize))
                    + (down * ((row + 0.5f - (TileHeight / 2f)) * TexelSize));

                BGRA expected = Marker(flipX ? TileWidth - 1 - column : column, row);
                uint actual = frame[PixelOfFloor(point)];

                Assert.True(Is(actual, expected), $"Texel ({column}, {row}) is 0x{actual:X8}, not 0x{expected.Value:X8}");
            }
        }
    }

    private static int PixelOfFloor(Vector2 point)
    {
        float depth = point.X - Eye.X;
        float x = (Width / 2f) - ((point.Y - Eye.Y) / depth * Width * EngineConstants.HeightToWidthRatio);
        float y = (Height / 2f) + (EyeHeight / depth * Height);

        return ((int)y * Width) + (int)x;
    }
}
