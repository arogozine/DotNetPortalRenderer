using RenderingEngine.Engine;
using SoftwareRendererModels.FixedState;

namespace RenderingEngine.MapLoader;

internal static class BuildOffsetPass
{
    internal static void RecalculateOffsets(List<SectorDefinition> sectorList, AssetStore assets)
    {
        Span<SectorDefinition> sectors = CollectionsMarshal.AsSpan(sectorList);

        for (int s = 0; s < sectors.Length; s++)
        {
            SectorDefinition sector = sectors[s];
            LineDefinition firstWall = sector.Walls[0];

            if (sector.Settings.HasFlag(MapSectorSettings.SlopeFloor) || sector.Settings.HasFlag(MapSectorSettings.RotateFloor))
            {
                sector.RotationFloor = CalculateAngle(firstWall);
            }

            if (sector.Settings.HasFlag(MapSectorSettings.SlopeCeiling) || sector.Settings.HasFlag(MapSectorSettings.RotateCeiling))
            {
                sector.RotationCeiling = CalculateAngle(firstWall);
            }

            foreach (LineDefinition line in sector.Walls)
            {
                if (line.SectorTo is { } sectorTo && sectorTo != -1)
                {
                    int sectorHeight = sector.Ceiling - sector.Floor;

                    SectorDefinition neighborSector = sectors[sectorTo];
                    int floorOffset = neighborSector.Floor - sector.Floor;
                    int ceilOffset = neighborSector.Ceiling - sector.Ceiling;

                    if (floorOffset < 0)
                    {
                        floorOffset = 0;
                    }

                    if (ceilOffset > 0)
                    {
                        ceilOffset = 0;
                    }

                    // don't draw beyond the bounds
                    if (ceilOffset < -sectorHeight)
                    {
                        ceilOffset = -sectorHeight;
                    }

                    if (floorOffset > sectorHeight)
                    {
                        floorOffset = sectorHeight;
                    }

                    GameTextureInfo lowerTextureInfo = line.LowerTexture!;
                    GameTextureInfo upperTextureInfo = line.UpperTexture!;

                    GameTexture lowerTexture = assets.GetTexture(lowerTextureInfo);
                    GameTexture upperTexture = assets.GetTexture(upperTextureInfo);

                    (float upperXScale, float upperYScale) = DetermineScale(upperTextureInfo, upperTexture);
                    (float lowerXScale, float lowerYScale) = DetermineScale(lowerTextureInfo, lowerTexture);

                    upperTextureInfo.YScale = upperYScale;
                    upperTextureInfo.XScale = upperXScale;
                    lowerTextureInfo.YScale = lowerYScale; // 0.0078125
                    lowerTextureInfo.XScale = lowerXScale; // 1

                    float windowEndY = sectorHeight - floorOffset;

                    if (lowerTextureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.FromSectorBottom))
                    {
                        float remainder = lowerYScale * windowEndY;
                        remainder -= MathF.Floor(remainder);

                        float potentialYOffset = lowerTexture.Height - lowerTexture.Height * remainder; // AI Assisted: use the lower tile's own height

                        lowerTextureInfo.YOffset -= (int)potentialYOffset;
                        lowerTextureInfo.YOffset = SharedHelpers.EnsureOffsetIsPositive(lowerTextureInfo.Height, lowerTextureInfo.YOffset);
                        Debug.Assert(lowerTextureInfo.YOffset >= 0);
                    }

                    if (!upperTextureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.FromSectorBottom))
                    {
                        float remainder = upperYScale * ceilOffset;
                        remainder -= MathF.Floor(remainder);

                        float potentialYOffset = upperTexture.Height - upperTexture.Height * remainder;

                        upperTextureInfo.YOffset -= (int)potentialYOffset;
                        upperTextureInfo.YOffset = SharedHelpers.EnsureOffsetIsPositive(upperTexture.Height, upperTextureInfo.YOffset);
                        Debug.Assert(upperTextureInfo.YOffset >= 0);
                    }

                    if (line.MiddleTexture is { } middleTextureInfo)
                    {
                        (float middleXScale, float middleYScale) = DetermineScale(middleTextureInfo);

                        middleTextureInfo.YScale = middleYScale;
                        middleTextureInfo.XScale = middleXScale;
                    }
                }
                else
                {
                    GameTextureInfo middleTexture = line.MiddleTexture!;
                    int sectorHeight = sector.Ceiling - sector.Floor;

                    if (sectorHeight == 0)
                    {
                        continue;
                    }

                    (float xScale, float yScale) = DetermineScale(middleTexture);
                    middleTexture.YScale = yScale;
                    middleTexture.XScale = xScale;

                    float amountOnSector = yScale * sectorHeight;

                    // if 1:1 scaling with sector height, do nothing
                    if (amountOnSector != 1f)
                    {
                        if (middleTexture.RenderingOptions.HasFlag(TextureRenderingOptions.FromSectorBottom))
                        {
                            float remainder = amountOnSector - MathF.Floor(amountOnSector);

                            if (remainder != 0f)
                            {
                                float potentialYOffset = middleTexture.Height - middleTexture.Height * remainder;
                                middleTexture.YOffset += float.ConvertToIntegerNative<int>(potentialYOffset);
                                middleTexture.YOffset = SharedHelpers.EnsureOffsetIsPositive(middleTexture.Height, middleTexture.YOffset);

                                Debug.Assert(middleTexture.YOffset >= 0);
                            }
                        }
                    }
                }
            }
        }

        return;

        static float CalculateAngle(LineDefinition firstWall) // AI Assisted: exact angle instead of quadrant fix-ups
        {
            (float x1, float y1) = firstWall.PointA.Point;
            (float x2, float y2) = firstWall.PointB.Point;

            return FlatTextureOrientation.WallAlignmentAngle(x2 - x1, y2 - y1);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (float XScale, float YScale) DetermineScale(GameTextureInfo textureInfo)
    {
        int xScale = (int)textureInfo.XScale!;
        int yScale = (int)textureInfo.YScale!;

        float x = ((float)(xScale << 3) / textureInfo.Width);
        float y = ((yScale / 16f) / textureInfo.Height);

        return (x, y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (float XScale, float YScale) DetermineScale(GameTextureInfo textureInfo, GameTexture wallTexture)
    {
        int xScale = (int)textureInfo.XScale!;
        int yScale = (int)textureInfo.YScale!;

        float x = ((float)(xScale << 3) / wallTexture.Width);
        float y = ((yScale / 16f) / wallTexture.Height);

        return (x, y);
    }
}
