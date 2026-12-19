using DoomAssetLoader;
using DoomAssetLoader.Decorate;
using DoomAssetLoader.Map;
using DoomAssetLoader.Udmf;
using DoomAssetLoader.Wad;
using RenderingEngine.Engine;
using SoftwareRendererModels;
using SoftwareRendererModels.FixedState;

namespace RenderingEngine.MapLoader;

[SkipLocalsInit]
internal static class UdmfMapConverter
{
    internal static MapDefinition ExtractDoomMap(WadFile wad, WadLump textLump, string mapName, AssetStore assets)
    {
        var map = WadLumpParser.ReadTextMap(textLump);

        ReadOnlySpan<UdmfSector> sectorDefs = CollectionsMarshal.AsSpan(map.Sectors);
        ReadOnlySpan<UdmfLinedef> lineDefs = CollectionsMarshal.AsSpan(map.Linedefs);
        ReadOnlySpan<UdmfVertex> verticies = CollectionsMarshal.AsSpan(map.Vertices);
        ReadOnlySpan<UdmfThing> things = CollectionsMarshal.AsSpan(map.Things);
        List<DecorateActor>? decorateActors = wad[LumpType.Decorate] is { } decorateLump
            ? WadLumpParser.ReadDecorate(decorateLump)
            : null;
        List<SpriteBuilder> sprites = DoomSpriteConverter.ExtractSprites(things, decorateActors, assets);

        UdmfThing? player1Start = null;
        for (int i = 0; i < things.Length; i++)
        {
            UdmfThing thing = things[i];

            if (thing.Type == (int)ThingType.Player1Start)
            {
                player1Start = thing;
                break;
            }
        }

        if (player1Start == null)
        {
            throw new ArgumentException("No Player 1 Start", nameof(textLump));
        }

        Dictionary<int, List<DoomMapConverter.LineInfo>> sectorToLinedefs = DoomMapConverter.GetSectorToLineDefs(map, sectorDefs.Length);

        var sectors = new List<SectorBuilder>();

        for (int i = 0; i < sectorDefs.Length; i++)
        {
            UdmfSector sector = sectorDefs[i];

            if (!sectorToLinedefs.TryGetValue(i, out List<DoomMapConverter.LineInfo>? lines))
            {
                continue;
            }

            int ceiling = sector.HeightCeiling;
            int floor = sector.HeightFloor;

            SectorBuilder mapSector = new()
            {
                Id = i,
                Settings = default,
                Ceiling = ceiling,
                Floor = floor,
                FloorTexture = GetFloorTextureInfo(sector),
                CeilingTexture = GetCeilingTextureInfo(sector),
                FloorShade = DoomMapConverter.ClampSectorShade(sector.LightLevel),
                CeilingShade = DoomMapConverter.ClampSectorShade(sector.LightLevel),
                RotationCeiling = ToRadians(sector.RotationCeiling),
                RotationFloor = ToRadians(sector.RotationFloor)
            };

            foreach (DoomMapConverter.LineInfo lineInfo in lines)
            {
                UdmfLinedef linedef = lineDefs[lineInfo.LineDefId];
                UdmfVertex vertex1 = verticies[linedef.V1];
                UdmfVertex vertex2 = verticies[linedef.V2];

                TextureInfoBuilder? middleTexture = DoomMapConverter.ToTextureInfo(lineInfo.MiddleTexture, lineInfo.XOffsetMid, lineInfo.YOffsetMid, lineInfo.LowerUnpegged, assets);
                if (middleTexture is not null)
                {
                    middleTexture.Alpha = linedef.Alpha ?? 1f;
                }

                bool twoSided = linedef.TwoSided ?? false;

                var line = new LineBuilder
                {
                    Id = lineInfo.LineDefId,
                    PointA = lineInfo.Left ? DoomMapConverter.ToVector(vertex2, linedef.V2) : DoomMapConverter.ToVector(vertex1, linedef.V1),
                    PointB = lineInfo.Left ? DoomMapConverter.ToVector(vertex1, linedef.V1) : DoomMapConverter.ToVector(vertex2, linedef.V2),
                    SectorTo = lineInfo.ParentSectorId,
                    UpperTexture = DoomMapConverter.ToTextureInfo(lineInfo.UpperTexture, lineInfo.XOffsetTop, lineInfo.YOffsetTop, !lineInfo.LowerUnpegged, assets),
                    MiddleTexture = middleTexture,
                    LowerTexture = DoomMapConverter.ToTextureInfo(lineInfo.LowerTexture, lineInfo.XOffsetBottom, lineInfo.YOffsetBottom, lineInfo.UpperUnpegged, assets),
                    UpperShade = sector.LightLevel,
                    LowerShade = sector.LightLevel,
                    TwoSided = twoSided,
                    Traversable = (linedef.Blocking ?? linedef.BlockPlayers) != true
                };

                mapSector.Walls.Add(line);
            }

            sectors.Add(mapSector);
        }

        DoomSkyPass.DetermineSkybox(sectors, mapName, assets);
        DoomOffsetPass.RecalculateOffsets(sectors, assets);
        TexturePropertiesPass.DetermineUntiledTextures(sectors);

        List<SectorDefinition> builtSectors = sectors.ConvertAll(sector => sector.Build());

        float viewAngle = MathF.PI * (player1Start.Angle / 180f);
        (int sectorId, int z) = DoomMapConverter.LocatePlayerStart(CollectionsMarshal.AsSpan(builtSectors), player1Start.X, player1Start.Y);

        return new MapDefinition
        {
            Player = new PlayerStartDefinition
            {
                ViewAngle = viewAngle,
                Where = (player1Start.X, player1Start.Y, z),
                Sector = sectorId
            },
            Sprites = sprites.Select(sprite => sprite.Build()).ToArray(),
            Sectors = builtSectors
        };

        TextureInfoBuilder GetCeilingTextureInfo(UdmfSector sector)
        {
            return new TextureInfoBuilder
            {
                Texture = assets.GetTexture(sector.TextureCeiling),
                XOffset = ToInt32(sector.XPanningCeiling),
                YOffset = ToInt32(sector.YPanningCeiling),
                Alpha = 0,
                RenderingOptions = TextureRenderingOptions.None,
                XScale = null,
                YScale = null,
                Palette = 0
            };
        }

        TextureInfoBuilder GetFloorTextureInfo(UdmfSector sector)
        {
            return new TextureInfoBuilder
            {
                Texture = assets.GetTexture(sector.TextureFloor),
                XOffset = ToInt32(sector.XPanningFloor),
                YOffset = ToInt32(sector.YPanningFloor),
                Alpha = 0,
                RenderingOptions = TextureRenderingOptions.None,
                XScale = null,
                YScale = null,
                Palette = 0
            };
        }

        [return: NotNullIfNotNull(nameof(angle))]
        static float? ToRadians(float? angle)
        {
            if (angle is null || angle == 0f)
            {
                return null;
            }

            return MathF.PI * (angle.Value / 180f);
        }

        static int ToInt32(float? value) => (int)(value ?? 0f);
    }
}
