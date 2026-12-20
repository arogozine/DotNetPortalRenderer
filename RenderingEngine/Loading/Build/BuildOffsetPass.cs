using SoftwareRendererModels.FixedState;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Loading.Build;

internal static class BuildOffsetPass
{
    internal static void RecalculateOffsets(List<SectorBuilder> sectorList, AssetStore assets)
    {
        Span<SectorBuilder> sectors = CollectionsMarshal.AsSpan(sectorList);

        for (int s = 0; s < sectors.Length; s++)
        {
            SectorBuilder sector = sectors[s];
            LineBuilder firstWall = sector.Walls[0];

            if (sector.Settings.HasFlag(MapSectorSettings.SlopeFloor) || sector.Settings.HasFlag(MapSectorSettings.RotateFloor))
            {
                sector.RotationFloor = CalculateAngle(firstWall);
            }

            if (sector.Settings.HasFlag(MapSectorSettings.SlopeCeiling) || sector.Settings.HasFlag(MapSectorSettings.RotateCeiling))
            {
                sector.RotationCeiling = CalculateAngle(firstWall);
            }

            foreach (LineBuilder line in sector.Walls)
            {
                if (line.SectorTo is { } sectorTo && sectorTo != -1)
                {
                    int sectorHeight = sector.Ceiling - sector.Floor;

                    SectorBuilder neighborSector = sectors[sectorTo];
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

                    TextureInfoBuilder lowerTextureInfo = line.LowerTexture!;
                    TextureInfoBuilder upperTextureInfo = line.UpperTexture!;

                    GameTexture lowerTexture = assets.GetTexture(lowerTextureInfo.Name);
                    GameTexture upperTexture = assets.GetTexture(upperTextureInfo.Name);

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
                    TextureInfoBuilder middleTexture = line.MiddleTexture!;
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

        static float CalculateAngle(LineBuilder firstWall) // AI Assisted: exact angle instead of quadrant fix-ups
        {
            (float x1, float y1) = firstWall.PointA.Point;
            (float x2, float y2) = firstWall.PointB.Point;

            return FlatTextureOrientation.WallAlignmentAngle(x2 - x1, y2 - y1);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (float XScale, float YScale) DetermineScale(TextureInfoBuilder textureInfo)
    {
        int xScale = (int)textureInfo.XScale!;
        int yScale = (int)textureInfo.YScale!;

        float x = ((float)(xScale << 3) / textureInfo.Width);
        float y = ((yScale / 16f) / textureInfo.Height);

        return (x, y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (float XScale, float YScale) DetermineScale(TextureInfoBuilder textureInfo, GameTexture wallTexture)
    {
        int xScale = (int)textureInfo.XScale!;
        int yScale = (int)textureInfo.YScale!;

        float x = ((float)(xScale << 3) / wallTexture.Width);
        float y = ((yScale / 16f) / wallTexture.Height);

        return (x, y);
    }
}
