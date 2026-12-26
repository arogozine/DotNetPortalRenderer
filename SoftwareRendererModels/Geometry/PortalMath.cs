namespace SoftwareRendererModels.Geometry;

/// <summary>
/// how the openings of two joined sectors meet.
/// AI Assisted.
/// </summary>
internal static class PortalMath
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (float SectorHeight, float CeilingOffset, float FloorOffset) CalculatePortalOffsets(float floorA, float ceilA, float floorB, float ceilB)
    {
        float sectorHeight = ceilA - floorA;
        float floorOffset = floorB - floorA;
        float ceilOffset = ceilB - ceilA;

        if (floorOffset < 0f)
        {
            floorOffset = 0f;
        }

        if (ceilOffset > 0f)
        {
            ceilOffset = 0f;
        }

        if (ceilOffset < -sectorHeight)
        {
            ceilOffset = -sectorHeight;
        }

        if (floorOffset > sectorHeight)
        {
            floorOffset = sectorHeight;
        }

        return (sectorHeight, ceilOffset, floorOffset);
    }
}
