using System.Numerics;
using RenderingEngine.Loading.Common;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using Xunit;
using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public unsafe class OneWayWallTests
{
    private const int Width = 320;
    private const int Height = 200;

    // texels of zero are drawn by a solid wall and skipped by a transparent one
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void DrawOneWayWall_HidesTheSectorBehindIt(bool oneWay, bool hidden)
    {
        using var renderer = CreateDoomRenderer(Width, Height, DoorwayRooms(oneWay));
        var player = PlayerAt(64, 128);

        uint[] frame = new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();

        Assert.Equal(hidden, Is(frame[(Height / 2 * Width) + (Width / 2)], default));
    }

    // the doorway is 192 units away, so height z is on row Height / 2 + (41 - z) / 192 * Height
    [Fact]
    public void DrawOneWayWall_FillsBetweenTheSteps()
    {
        BGRA upper = new(0xFFFF00FF);
        BGRA middle = new(0xFF00FFFF);
        BGRA lower = new(0xFFFFFF00);

        uint[] frame = Render(SteppedOneWayRooms(upper, middle, lower), []);

        Assert.True(Is(frame[Row(112)], upper));
        Assert.True(Is(frame[Row(64)], middle));
        Assert.True(Is(frame[Row(16)], lower));

        static int Row(float z) => (int)((Height / 2) + ((41f - z) / 192f * Height)) * Width + (Width / 2);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void DrawOneWayWall_HidesTheSpritesBehindIt(bool oneWay, bool visible)
    {
        BGRA red = new(0xFFFF0000);
        SpriteDefinition sprite = new SpriteBuilder
        {
            Id = 1,
            SectorId = 1,
            Location = new Vector2(384, 128),
            Angle = 0f,
            Height = 0f,
            Texture = Solid(red)
        }.Build();

        uint[] frame = Render(DoorwayRooms(oneWay), [TestSprites.Parse(sprite, 0)]);

        Assert.Equal(visible, frame.Any(pixel => Is(pixel, red)));
    }

    private static uint[] Render(RenderableSector[] sectors, RenderableSprite[] sprites)
    {
        using var renderer = CreateDoomRenderer(Width, Height, sectors, sprites);
        var player = PlayerAt(64, 128);

        return new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();
    }
}
