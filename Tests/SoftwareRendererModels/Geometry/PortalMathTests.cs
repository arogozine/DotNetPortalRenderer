using SoftwareRendererModels.Geometry;

namespace Tests.SoftwareRendererModels.Geometry;

// AI Assisted
public class PortalMathTests
{
    [Theory]
    [InlineData(0f, 100f, 20f, 80f, 100f, -20f, 20f)]
    [InlineData(0f, 100f, -20f, 120f, 100f, 0f, 0f)]
    [InlineData(0f, 100f, 150f, 200f, 100f, 0f, 100f)]
    [InlineData(0f, 100f, -200f, -50f, 100f, -100f, 0f)]
    public void CalculatePortalOffsets_NeighborHeights_ClampsOffsetsToTheSector(
        float floorA, float ceilA, float floorB, float ceilB, float sectorHeight, float ceilingOffset, float floorOffset)
    {
        var offsets = PortalMath.CalculatePortalOffsets(floorA, ceilA, floorB, ceilB);

        Assert.Equal((sectorHeight, ceilingOffset, floorOffset), offsets);
    }
}
