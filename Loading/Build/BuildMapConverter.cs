using BuildAssetLoader.Map;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using Loading.Common;

namespace Loading.Build;

// AI Assisted
internal static class BuildMapConverter
{
    private static (TextureRenderingOptions, int XScale, int YScale) ToTextureRenderingOptions(Stat stat)
    {
        int xScale = 1;
        int yScale = 1;

        TextureRenderingOptions options = default;

        if (stat.HasFlag(Stat.Parallaxing))
        {
            options |= TextureRenderingOptions.Skybox;
        }

        if (stat.HasFlag(Stat.XFlip))
        {
            options |= TextureRenderingOptions.FlipX;
        }

        if (stat.HasFlag(Stat.YFlip))
        {
            options |= TextureRenderingOptions.FlipY;
        }

        if (stat.HasFlag(Stat.SwapXy))
        {
            options |= TextureRenderingOptions.SwapXY;
        }

        if (!stat.HasFlag(Stat.DoubleSmooshiness))
        {
            xScale = 2;
            yScale = 2;
        }

        if (stat.HasFlag(Stat.AlignTexture))
        {
            options |= TextureRenderingOptions.AlignWithFirstWall;
        }

        if (stat.HasFlag(Stat.Sloped))
        {
            options |= TextureRenderingOptions.Sloped;
        }

        return (options, xScale, yScale);
    }

    private static TextureRenderingOptions ToTextureRenderingOptions(WallCStat stat, bool bottomsSwapped)
    {
        TextureRenderingOptions options = default;

        if (stat.HasFlag(WallCStat.AlignPictureOnBottom))
        {
            options |= TextureRenderingOptions.FromSectorBottom;
        }
        else
        {
            options |= TextureRenderingOptions.FromSectorTop;
        }

        if (stat.HasFlag(WallCStat.XFlipped))
        {
            options |= TextureRenderingOptions.MirrorX;
        }

        if (stat.HasFlag(WallCStat.YFlipped))
        {
            options |= TextureRenderingOptions.FlipY;
        }

        if (bottomsSwapped)
        {
            options |= TextureRenderingOptions.FromLower;
        }

        if (stat.HasFlag(WallCStat.Rotate90))
        {
            throw new NotImplementedException();
        }

        return options;
    }

    internal static MapData ExtractBuildMap(MapFile mapFile, Dictionary<int, ConAnimationImporter.SpriteAnimationInfo> spriteToAngleFrames, AssetStore assets)
    {
        StartingPosition startingPosition = mapFile.StartingPosition;
        Span<SectorType> grpSectors = mapFile.Sectors;
        Span<WallType> walls = mapFile.Walls;
        Span<SpriteType> sprites = mapFile.Sprites;

        int ij = 0;

        var sectors = new List<SectorBuilder>(grpSectors.Length);

        for (int i = 0; i < grpSectors.Length; i++)
        {
            ref readonly SectorType sector = ref grpSectors[i];

            SectorBuilder mapSector = ParseSectorType(i, in sector, assets);

            int wallStart = sector.WallPtr;
            int wallEnd = wallStart + sector.WallNum;

            for (int j = wallStart; j < wallEnd; j++)
            {
                ref readonly WallType wall = ref walls[j];
                ref readonly WallType point2Wall = ref walls[wall.Point2];
                ref readonly WallType nextWall = ref wall;

                // If the wall has cstat 2 applied to it (CSTAT_WALL_BOTTOM_SWAP) than the bottom half's attributes are applied to the current wall's nextwall
                // https://wiki.eduke32.com/wiki/Cstat_(wall)
                if (wall.CStat.HasFlag(WallCStat.BottomsInvisibleWallsSwapped) && wall.NextWall != -1)
                {
                    nextWall = ref walls[wall.NextWall];
                }

                var line = new LineBuilder
                {
                    Id = ij,
                    PointA = GetPoint(in wall),
                    PointB = GetPoint(in point2Wall),
                    SectorTo = wall.NextSector == -1 ? null : wall.NextSector,
                    UpperTexture = GetTextureInfo(in wall, in wall, false, assets),
                    MiddleTexture = GetTextureInfo(in wall, in wall, true, assets),
                    LowerTexture = GetTextureInfo(in wall, in nextWall, false, assets),
                    UpperShade = wall.Shade,
                    LowerShade = nextWall.Shade,
                    Traversable = !wall.CStat.HasFlag(WallCStat.BlockingWallClipmove),
                    IsOneWay = wall.NextSector != -1 && wall.CStat.HasFlag(WallCStat.OneWayWall)
                };

                ij++;

                mapSector.Walls.Add(line);
            }

            sectors.Add(mapSector);
        }

        BuildMirrorPass.DetermineMirrors(sectors, assets);
        BuildOffsetPass.RecalculateOffsets(sectors, assets);
        BuildSkyPass.DetermineSkyboxWalls(sectors, assets);
        BuildSkyPass.GenerateSpecialSkyboxTextures(sectors, assets);
        TexturePropertiesPass.DetermineUntiledTextures(sectors);

        (MapSector[] builtSectors, SectorState[] states) = SectorBuilder.BuildAll(sectors);

        return new MapData
        {
            Player = new PlayerStartDefinition
            {
                ViewAngle = DetermineAngleInRadians(startingPosition.Angle),
                Where = (DetermineXLocation(startingPosition.PosX), DetermineYLocation(startingPosition.PosY), DetermineZLocation(startingPosition.PosZ)),
                Sector = startingPosition.SectorNumber
            },
            Sectors = builtSectors,
            InitialSectors = states,
            InitialSprites = BuildSpriteConverter.ExtractSprites(sprites, grpSectors, spriteToAngleFrames, assets).Select(sprite => sprite.Build()).ToArray()
        };

    }

    internal static Vector2 GetPoint(in WallType wall)
    {
        float x = DetermineXLocation(wall.X);
        float y = DetermineYLocation(wall.Y);

        return new Vector2(x, y);
    }

    internal static SectorBuilder ParseSectorType(int index, in SectorType sector, AssetStore assets)
    {
        int ceiling = DetermineZLocation(sector.CeilingZ);
        int floor = DetermineZLocation(sector.FloorZ);

        string floorTexture = BuildTextureImporter.ToTile(sector.FloorPicNum);
        string ceilingTexture = BuildTextureImporter.ToTile(sector.CeilingPicNum);

        (TextureRenderingOptions floorRenderingOptions, int floorXScale, int floorYScale) = ToTextureRenderingOptions(sector.FloorStat);
        (TextureRenderingOptions ceilingRenderingOptions, int ceilXScale, int ceilYScale) = ToTextureRenderingOptions(sector.CeilingStat);

        MapSectorSettings settings = default;

        if (ceilingRenderingOptions.HasFlag(TextureRenderingOptions.Sloped) && sector.CeilingHeiNum != 0f)
        {
            settings |= MapSectorSettings.SlopeCeiling;
        }

        if (ceilingRenderingOptions.HasFlag(TextureRenderingOptions.AlignWithFirstWall))
        {
            settings |= MapSectorSettings.RotateCeiling;
        }

        if (floorRenderingOptions.HasFlag(TextureRenderingOptions.Sloped) && sector.FloorHeiNum != 0f)
        {
            settings |= MapSectorSettings.SlopeFloor;
        }

        if (floorRenderingOptions.HasFlag(TextureRenderingOptions.AlignWithFirstWall))
        {
            settings |= MapSectorSettings.RotateFloor;
        }

        return new SectorBuilder()
        {
            Id = index,
            Settings = settings,
            Ceiling = ceiling,
            Floor = floor,
            FloorTexture = new TextureInfoBuilder
            {
                Texture = assets.GetTexture(floorTexture),
                XOffset = 0,
                YOffset = 0,
                XPanning = sector.FloorXPanning,  // panning is resolved per renderer with sub-texel precision
                YPanning = sector.FloorYPanning,
                XScale = floorXScale,
                YScale = floorYScale,
                RenderingOptions = floorRenderingOptions,
                Alpha = 1f,
                Palette = sector.FloorPal
            },
            CeilingTexture = new TextureInfoBuilder
            {
                Texture = assets.GetTexture(ceilingTexture),
                XOffset = 0,
                YOffset = 0,
                XPanning = sector.CeilingXPanning,
                YPanning = sector.CeilingYPanning,
                XScale = ceilXScale,
                YScale = ceilYScale,
                RenderingOptions = ceilingRenderingOptions,
                Alpha = 1f,
                Palette = sector.CeilingPal
            },
            FloorShade = sector.FloorShade,
            CeilingShade = sector.CeilingShade,
            WallShade = sector.FloorShade,  // not used, as every wall has its own
            CeilingSlope = sector.CeilingHeiNum == 0f ? null : (sector.CeilingHeiNum / 4096f),
            FloorSlope = sector.FloorHeiNum == 0f ? null : (sector.FloorHeiNum / 4096f)
        };

    }

    internal static TextureInfoBuilder? GetTextureInfo(in WallType wall, in WallType textureWall, bool middleTexture, AssetStore assets)
    {
        short picNum;

        if (middleTexture && wall.NextSector != -1)
        {
            if (!wall.CStat.HasFlag(WallCStat.MaskingWall) && !wall.CStat.HasFlag(WallCStat.OneWayWall))
            {
                return null;
            }

            picNum = textureWall.OverPicNum;
        }
        else
        {
            picNum = textureWall.PicNum;
        }

        string textureName = BuildTextureImporter.ToTile(picNum);

        TextureRenderingOptions renderingOptions = ToTextureRenderingOptions(textureWall.CStat, !Unsafe.AreSame(in wall, in textureWall));

        (int xOffset, int yOffset) = CalculateOffset(in textureWall, textureName, assets);
        float alpha = textureWall.CStat.HasFlag(WallCStat.Transluscence) ? 0.5f : 1.0f;

        // swapped bottoms keep the x-flip of the drawn wall, which only picks the end U is measured from
        if ((textureWall.CStat ^ wall.CStat).HasFlag(WallCStat.XFlipped))
        {
            renderingOptions ^= TextureRenderingOptions.MirrorX;
        }

        int scaleX = wall.XRepeat;
        int scaleY = wall.YRepeat;

        return new TextureInfoBuilder
        {
            Texture = assets.GetTexture(textureName),
            XOffset = xOffset,
            YOffset = yOffset,
            XScale = scaleX,
            YScale = scaleY,
            RenderingOptions = renderingOptions,
            Alpha = alpha,
            Palette = textureWall.Pal  // swapped bottoms take their palette from the other wall
        };
    }

    internal static float DetermineYLocation(float coordinate)
    {
        coordinate /= 8f;
        return coordinate;
    }

    internal static float DetermineXLocation(float coordinate)
    {
        coordinate /= 8f;
        return coordinate * -1;
    }

    internal static int DetermineZLocation(int coordinate)
    {
        coordinate /= 128;
        // build engine coordinates are upside down
        return coordinate * -1;
    }

    internal static float DetermineAngleInRadians(ushort angle)
    {
        return MathF.PI * (angle / 1024f);
    }

    private static (int XOffset, int YOffset) CalculateOffset(in WallType wall, string textureName, AssetStore assets)
    {
        GameTexture texture = assets.GetTexture(textureName);

        // YPanning is 1/256 of the tile height rounded up to a power of two
        int heightLog2 = BitOperations.Log2((uint)texture.Height - 1u) + 1;
        int yPanning = heightLog2 >= 8 ? wall.YPanning << (heightLog2 - 8) : wall.YPanning >> (8 - heightLog2);

        return (wall.XPanning, yPanning);
    }
}
