using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading.Common;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
public unsafe class BottomRowRenderTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const float Size = 256f;

    private static RenderableSector[] CreateRoom()
    {
        SectorBuilder sector = EmptySector();

        sector.Walls.Add(Wall(0, new Vector2(Size, Size), new Vector2(Size, 0), Solid(BGRA.White)));
        sector.Walls.Add(Wall(1, new Vector2(Size, 0), new Vector2(0, 0), Solid(BGRA.White)));
        sector.Walls.Add(Wall(2, new Vector2(0, 0), new Vector2(0, Size), Solid(BGRA.White)));
        sector.Walls.Add(Wall(3, new Vector2(0, Size), new Vector2(Size, Size), Solid(BGRA.White)));

        return Map(sector);
    }

    [Fact]
    public void Render_SpriteReachingBelowTheScreen_CoversTheBottomRow()
    {
        GameTextureInfo texture = Solid(BGRA.Red).Build();
        Vector2 location = new((Size / 2) + 40, Size / 2);

        RenderableSprite sprite = TestSprites.Basic(location, halfWidth: 32, texture: texture);

        using var renderer = CreateDoomRenderer(Width, Height, CreateRoom(), [sprite]);
        var player = PlayerAt(Size / 2, Size / 2);

        ReadOnlySpan<uint> buffer = new(renderer.DrawFrame(player), Width * Height);

        Assert.True(Is(buffer[((Height - 1) * Width) + (Width / 2)], BGRA.Red));
    }

    [Fact]
    public void Render_FloorSpriteReachingBelowTheScreen_CoversTheBottomRow()
    {
        GameTextureInfo texture = Solid(BGRA.Red).Build();
        float near = (Size / 2) + 10;
        float far = (Size / 2) + 120;

        RenderableSprite sprite = TestSprites.Floor(
            new Vector2(near, (Size / 2) - 64), new Vector2(near, (Size / 2) + 64),
            new Vector2(far, (Size / 2) + 64), new Vector2(far, (Size / 2) - 64), texture: texture);

        using var renderer = CreateDoomRenderer(Width, Height, CreateRoom(), [sprite]);
        var player = PlayerAt(Size / 2, Size / 2);

        ReadOnlySpan<uint> buffer = new(renderer.DrawFrame(player), Width * Height);

        Assert.True(Is(buffer[((Height - 1) * Width) + (Width / 2)], BGRA.Red));
    }
}
