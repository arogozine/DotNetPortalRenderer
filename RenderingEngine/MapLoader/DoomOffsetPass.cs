using RenderingEngine.Engine;
using SoftwareRendererModels;
using SoftwareRendererModels.FixedState;

namespace RenderingEngine.MapLoader;

[SkipLocalsInit]
internal static class DoomOffsetPass
{
    // these can be positive, negative, and crazy big too
    // we want to normalize them to [0, texture size - 1]

    internal static void RecalculateOffsets(List<SectorDefinition> sectorList, AssetStore assets)
    {
        Span<SectorDefinition> sectors = CollectionsMarshal.AsSpan(sectorList);

        foreach (SectorDefinition sector in sectors)
        {
            foreach (LineDefinition line in sector.Walls)
            {
                GameTextureInfo? middleTextureInfo = line.MiddleTexture;

                if (line.SectorTo is { } sectorTo)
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

                    lowerTextureInfo.XOffset = DetermineXOffset(lowerTextureInfo, lowerTexture);
                    upperTextureInfo.XOffset = DetermineXOffset(upperTextureInfo, upperTexture);

                    lowerTextureInfo.YOffset = DetermineLowerTextureYOffset(floorOffset, lowerTextureInfo, lowerTexture);
                    upperTextureInfo.YOffset = DetermineUpperTextureYOffset(ceilOffset, upperTextureInfo, upperTexture);

                    if (middleTextureInfo is not null)
                    {
                        GameTexture middleTexture = assets.GetTexture(middleTextureInfo);
                        middleTextureInfo.XOffset = DetermineXOffset(middleTextureInfo, middleTexture);
                        // middleTextureInfo.YOffset = DetermineTextureYOffset(sector, middleTextureInfo, in middleTexture);
                    }
                }
                else if (middleTextureInfo is not null)
                {
                    GameTexture middleTexture = assets.GetTexture(middleTextureInfo);
                    middleTextureInfo.XOffset = DetermineXOffset(middleTextureInfo, middleTexture);
                    middleTextureInfo.YOffset = DetermineTextureYOffset(sector, middleTextureInfo, middleTexture);
                }
            }
        }
    }

    private static int DetermineLowerTextureYOffset(
        int floorOffset,
        GameTextureInfo textureInfo,
        GameTexture wallTexture)
    {
        int offset = textureInfo.YOffset;
        TextureRenderingOptions renderingOptions = textureInfo.RenderingOptions;
        int textureHeight = wallTexture.Height;
        int sectorHeight = floorOffset;

        offset = EnsureOffsetIsPositive(textureHeight, offset);

        if (renderingOptions.HasFlag(TextureRenderingOptions.FromBottom))
        {
            int offsetFromBottom = DetermineTextureOffsetFromBottom(textureHeight, sectorHeight);
            offset = offsetFromBottom - offset;
        }

        return EnsureOffsetIsPositive(textureHeight, offset);
    }

    private static int DetermineUpperTextureYOffset(
        int ceilingOffset,
        GameTextureInfo textureInfo,
        GameTexture wallTexture)
    {
        int offset = textureInfo.YOffset;
        TextureRenderingOptions renderingOptions = textureInfo.RenderingOptions;
        int textureHeight = wallTexture.Height;
        int sectorHeight = -ceilingOffset;

        offset = EnsureOffsetIsPositive(textureHeight, offset);

        if (renderingOptions.HasFlag(TextureRenderingOptions.FromBottom))
        {
            int offsetFromBottom = DetermineTextureOffsetFromBottom(textureHeight, sectorHeight);
            offset = offsetFromBottom + offset;
        }

        return EnsureOffsetIsPositive(textureHeight, offset);
    }

    private static int DetermineTextureYOffset(
        SectorDefinition sector,
        GameTextureInfo textureInfo,
        GameTexture wallTexture)
    {
        int offset = textureInfo.YOffset;
        TextureRenderingOptions renderingOptions = textureInfo.RenderingOptions;
        int textureHeight = wallTexture.Height;
        int sectorHeight = sector.Ceiling - sector.Floor;

        offset = EnsureOffsetIsPositive(textureHeight, offset);

        if (renderingOptions.HasFlag(TextureRenderingOptions.FromBottom) || renderingOptions.HasFlag(TextureRenderingOptions.FromSectorBottom))
        {
            int offsetFromBottom = DetermineTextureOffsetFromBottom(textureHeight, sectorHeight);
            offset = offsetFromBottom + offset;
        }

        return EnsureOffsetIsPositive(textureHeight, offset);
    }

    private static int DetermineTextureOffsetFromBottom(int textureHeight, int sectorHeight)
    {
        if (sectorHeight >= textureHeight)
        {
            return sectorHeight % textureHeight;
        }
        else
        {
            return textureHeight - sectorHeight;
        }
    }

    private static int DetermineXOffset(GameTextureInfo textureInfo, GameTexture wallTexture)
    {
        int offset = textureInfo.XOffset;
        int textureWidth = wallTexture.Width;

        if (offset < 0)
        {
            offset = textureWidth + offset;
        }

        return EnsureOffsetIsPositive(wallTexture.Width, offset);
    }

    private static int EnsureOffsetIsPositive(int textureHeight, int offset)
    {
        offset %= textureHeight;

        if (offset < 0)
        {
            offset = textureHeight + offset;
        }

        return offset;
    }
}
