using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using System.Numerics;
using RenderingEngine.Loading.Common;
using RenderingEngine.Loading.Doom;

namespace Tests.RenderingEngine.Loading.Doom;

/// <summary>
/// The offsets of 64 by 64 textures on the walls of a sector from 0 to 100, after normalising to the texture's size.
/// AI Assisted.
/// </summary>
public class DoomOffsetPassTests
{
    private const TextureRenderingOptions Top = TextureRenderingOptions.FromTop;
    private const TextureRenderingOptions Bottom = TextureRenderingOptions.FromBottom;
    private const TextureRenderingOptions SectorBottom = TextureRenderingOptions.FromSectorBottom;

    private static TextureInfoBuilder Texture(TextureRenderingOptions options, int xOffset = 0, int yOffset = 8)
    {
        TextureInfoBuilder texture = Solid(BGRA.White);
        texture.RenderingOptions = options;
        texture.XOffset = xOffset;
        texture.YOffset = yOffset;

        return texture;
    }

    // a portal leads into a sector with the given floor and ceiling
    private static void Recalculate(LineBuilder line, int neighborFloor = 0, int neighborCeiling = 100)
    {
        var assets = new AssetStore();
        assets.Add("solid", Solid(BGRA.White).Texture);

        SectorBuilder sector = EmptySector(0);
        sector.Ceiling = 100;
        sector.Walls.Add(line);

        SectorBuilder neighbor = EmptySector(1);
        neighbor.Floor = neighborFloor;
        neighbor.Ceiling = neighborCeiling;

        DoomOffsetPass.RecalculateOffsets([sector, neighbor], assets);
    }

    private static LineBuilder Line(TextureInfoBuilder? middle, int? sectorTo = null) => Wall(0, Vector2.Zero, Vector2.UnitX, middle, sectorTo);

    [Theory]
    [InlineData(Top, 8)]
    [InlineData(Bottom, 44)]
    [InlineData(SectorBottom, 44)]
    public void RecalculateOffsets_SolidWall_IsAnchoredByItsPegFlag(TextureRenderingOptions options, int expected)
    {
        TextureInfoBuilder middle = Texture(options);

        Recalculate(Line(middle));

        Assert.Equal(expected, middle.YOffset);
    }

    [Theory]
    [InlineData(24, Top, 8)]
    [InlineData(24, Bottom, 32)]
    [InlineData(72, Bottom, 0)]    // a step higher than the texture
    [InlineData(-24, Bottom, 56)]  // no step
    [InlineData(150, Bottom, 28)]  // the step ends at the ceiling
    public void RecalculateOffsets_LowerTexture_IsAnchoredToTheStep(int neighborFloor, TextureRenderingOptions options, int expected)
    {
        LineBuilder line = Line(null, sectorTo: 1);
        line.LowerTexture = Texture(options);
        line.UpperTexture = Texture(Top);

        Recalculate(line, neighborFloor: neighborFloor, neighborCeiling: 200);

        Assert.Equal(expected, line.LowerTexture.YOffset);
    }

    [Theory]
    [InlineData(80, Top, 8)]
    [InlineData(80, Bottom, 52)]
    [InlineData(28, Bottom, 16)]   // a step higher than the texture
    [InlineData(150, Bottom, 8)]   // no step
    [InlineData(-50, Bottom, 44)]  // the step ends at the floor
    public void RecalculateOffsets_UpperTexture_IsAnchoredToTheStep(int neighborCeiling, TextureRenderingOptions options, int expected)
    {
        LineBuilder line = Line(null, sectorTo: 1);
        line.LowerTexture = Texture(Top);
        line.UpperTexture = Texture(options);

        Recalculate(line, neighborFloor: -100, neighborCeiling: neighborCeiling);

        Assert.Equal(expected, line.UpperTexture.YOffset);
    }

    [Fact]
    public void RecalculateOffsets_MiddleTextureOfAPortal_KeepsItsVerticalOffset()
    {
        TextureInfoBuilder middle = Texture(Bottom, xOffset: 70, yOffset: -100);
        LineBuilder line = Line(middle, sectorTo: 1);
        line.LowerTexture = Texture(Top);
        line.UpperTexture = Texture(Top);

        Recalculate(line);

        Assert.Equal((6, -100), (middle.XOffset, middle.YOffset));
    }

    [Theory]
    [InlineData(70, 6)]
    [InlineData(-10, 54)]
    [InlineData(-70, 58)]
    public void RecalculateOffsets_HorizontalOffset_WrapsIntoTheTexture(int offset, int expected)
    {
        TextureInfoBuilder middle = Texture(Top, xOffset: offset);

        Recalculate(Line(middle));

        Assert.Equal(expected, middle.XOffset);
    }
}
