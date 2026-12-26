using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using Xunit;
using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
// a see-through texture 48 texels tall, one texel per unit, across a doorway 128 units tall
public unsafe class MaskedWallTilingTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const int TileHeight = 48;

    private static readonly BGRA Red = new(0xFFFF0000);

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    public void DrawTransparentWall_InBuild_RepeatsDownTheOpening(float alpha)
    {
        // one repeat and two repeats below the first, both heights show the same texel row
        bool[] first = PaintedColumns(108f, alpha);

        Assert.Contains(true, first);
        Assert.Equal(first, PaintedColumns(60f, alpha));
        Assert.Equal(first, PaintedColumns(12f, alpha));
    }

    // which pixels of the row at height z the texture painted
    private static bool[] PaintedColumns(float z, float alpha)
    {
        int row = (int)((Height / 2) + ((41f - z) / 192f * Height)) * Width;
        uint[] behind = Render(default, alpha);
        uint[] frame = Render(Red, alpha);

        return [.. Enumerable.Range(row, Width).Select(i => frame[i] != behind[i])];
    }

    private static uint[] Render(BGRA color, float alpha)
    {
        TextureInfoBuilder middle = Solid(default);
        // striped, so that reading past the end of a column lands on an empty one
        BGRA[] texels = [.. Enumerable.Range(0, 64 * TileHeight).Select(i => i % 2 == 0 ? color : default)];
        middle.Texture = new DoomTexture("masked", 64, TileHeight, texels);
        middle.XScale = 1f;
        middle.YScale = 1f / TileHeight;
        middle.Alpha = alpha;

        var assets = Assets();
        assets.Add("masked", middle.Texture);

        using var renderer = new BuildRenderer(Width, Height, assets, new TextureStore())
        {
            Sprites = [],
            Sectors = MaskedRooms(middle)
        };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64, Y = 128, Z = 41f };

        return new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();
    }
}
