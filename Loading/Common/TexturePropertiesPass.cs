using SoftwareRendererModels.Map;
using SoftwareRendererModels.Geometry;

namespace Loading.Common;

// AI Assisted
// decides whether a wall texture tiles vertically. Runs last, after the offset passes, so the offsets it reads are final.
internal static class TexturePropertiesPass
{
    private const float MaxScale = 1f;

    internal static void DetermineUntiledTextures(List<SectorBuilder> sectorList)
    {
        ReadOnlySpan<SectorBuilder> sectors = CollectionsMarshal.AsSpan(sectorList);

        for (int s = 0; s < sectors.Length; s++)
        {
            SectorBuilder sector = sectors[s];

            foreach (LineBuilder wall in sector.Walls)
            {
                if (wall.SectorTo is null)
                {
                    if (wall.MiddleTexture is { } middleTexture && middleTexture.YOffset == 0)
                    {
                        middleTexture.YUntiled = IsUntiled(middleTexture.YScale, middleTexture.Height, sector.Ceiling - sector.Floor);
                    }

                    continue;
                }

                SectorBuilder neighborSector = sectors[wall.SectorTo.Value];

                if (sector.Settings.Sloped || neighborSector.Settings.Sloped)
                {
                    continue;
                }

                (_, float ceilingOffset, float floorOffset) = PortalMath.CalculatePortalOffsets(sector.Floor, sector.Ceiling, neighborSector.Floor, neighborSector.Ceiling);

                if (wall.UpperTexture is { } upperTexture && (upperTexture.YOffset == 0 || upperTexture.YOffset == ceilingOffset))
                {
                    ceilingOffset = -ceilingOffset;
                    upperTexture.YUntiled = IsUntiled(upperTexture.YScale, upperTexture.Height, ceilingOffset);
                }

                if (wall.LowerTexture is { } lowerTexture && lowerTexture.YOffset == 0)
                {
                    lowerTexture.YUntiled = IsUntiled(lowerTexture.YScale, lowerTexture.Height, floorOffset);
                }
            }
        }
    }

    private static bool IsUntiled(float? yScale, int textureHeight, float distance)
    {
        return yScale is { } scale ? scale * distance <= MaxScale : textureHeight <= distance;
    }
}
