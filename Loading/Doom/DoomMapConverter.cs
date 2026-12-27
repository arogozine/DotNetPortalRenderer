using SoftwareRendererModels;
using SoftwareRendererModels.Geometry;
using DoomAssetLoader;
using DoomAssetLoader.Map;
using DoomAssetLoader.Udmf;
using DoomAssetLoader.Wad;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using Loading.Common;
using Sector = DoomAssetLoader.Map.Sector;

namespace Loading.Doom;

// AI Assisted
[SkipLocalsInit]
internal static class DoomMapConverter
{
    internal static MapData ExtractDoomMap(WadFile wad, string mapName, AssetStore assets)
    {
        ReadOnlySpan<Vertex> verticies = WadLumpParser.ReadVertexes(wad.GetMapLump(mapName, LumpType.Vertexes));
        ReadOnlySpan<Sidedef> sideDefs = WadLumpParser.ReadSideDefs(wad.GetMapLump(mapName, LumpType.SideDefs));
        Span<Linedef> lineDefs = WadLumpParser.ReadLineDefs(wad.GetMapLump(mapName, LumpType.LineDefs));
        Span<Sector> sectorDefs = WadLumpParser.ReadSectors(wad.GetMapLump(mapName, LumpType.Sectors));
        Span<Thing> things = WadLumpParser.ReadThings(wad.GetMapLump(mapName, LumpType.Things));
        List<SpriteBuilder> sprites = DoomSpriteConverter.ExtractSprites(things, assets);

        Thing? player1Start = null;
        for (int i = 0; i < things.Length; i++)
        {
            ref readonly Thing thing = ref things[i];

            if (thing.Type == ThingType.Player1Start)
            {
                player1Start = thing;
                break;
            }
        }

        if (!player1Start.HasValue)
        {
            throw new ArgumentException("No Player 1 Start", nameof(wad));
        }

        var sectorToLinedefs = GetSectorToLineDefs(lineDefs, sideDefs, sectorDefs.Length);

        var sectors = new List<SectorBuilder>(sectorDefs.Length);

        for (int i = 0; i < sectorDefs.Length; i++)
        {
            ref readonly Sector sector = ref sectorDefs[i];

            if (!sectorToLinedefs.TryGetValue(i, out List<LineInfo>? lines))
            {
                continue;
            }

            short ceiling = sector.CeilingHeight;
            short floor = sector.FloorHeight;

            SectorBuilder mapSector = new()
            {
                Id = i,
                Settings = default,
                Ceiling = ceiling,
                Floor = floor,
                FloorTexture = new TextureInfoBuilder
                {
                    Texture = assets.GetTexture(sector.FloorTexture),
                    Alpha = 0f,
                    RenderingOptions = TextureRenderingOptions.None,
                    XOffset = 0,
                    XScale = null,
                    YOffset = 0,
                    Palette = 0,
                    YScale = null
                },
                CeilingTexture = new TextureInfoBuilder
                {
                    Texture = assets.GetTexture(sector.CeilingTexture),
                    Alpha = 0f,
                    RenderingOptions = TextureRenderingOptions.None,
                    XOffset = 0,
                    XScale = null,
                    YOffset = 0,
                    Palette = 0,
                    YScale = null
                },
                FloorShade = ClampSectorShade(sector.LightLevel),
                CeilingShade = ClampSectorShade(sector.LightLevel),
                WallShade = sector.LightLevel
            };

            foreach (LineInfo lineInfo in lines)
            {
                ref readonly Linedef linedef = ref lineDefs[lineInfo.LineDefId];
                Vertex vertex1 = verticies[linedef.Vertex1];
                Vertex vertex2 = verticies[linedef.Vertex2];

                var line = new LineBuilder
                {
                    Id = lineInfo.LineDefId,
                    TwoSided = false,
                    PointA = lineInfo.Left ? ToVector(vertex1) : ToVector(vertex2),
                    PointB = lineInfo.Left ? ToVector(vertex2) : ToVector(vertex1),
                    SectorTo = lineInfo.ParentSectorId,
                    UpperTexture = ToTextureInfo(lineInfo.UpperTexture, lineInfo.XOffsetTop, lineInfo.YOffsetTop, !linedef.Flags.HasFlag(LinedefFlags.DontPegTop), assets),
                    MiddleTexture = ToTextureInfo(lineInfo.MiddleTexture, lineInfo.XOffsetMid, lineInfo.YOffsetMid, linedef.Flags.HasFlag(LinedefFlags.DontPegBottom), assets),
                    LowerTexture = ToTextureInfo(lineInfo.LowerTexture, lineInfo.XOffsetBottom, lineInfo.YOffsetBottom, linedef.Flags.HasFlag(LinedefFlags.DontPegBottom), assets),
                    UpperShade = null,
                    LowerShade = null,
                    Traversable = !linedef.Flags.HasFlag(LinedefFlags.Blocking)
                };

                mapSector.Walls.Add(line);
            }

            sectors.Add(mapSector);
        }

        DoomSkyPass.DetermineSkybox(sectors, mapName, assets);

        DoomOffsetPass.RecalculateOffsets(sectors, assets);
        TexturePropertiesPass.DetermineUntiledTextures(sectors);

        (MapSector[] builtSectors, SectorState[] states) = SectorBuilder.BuildAll(sectors);

        float radians = MathF.PI * (player1Start.Value.Angle / 180f);

        (int sectorId, float z) = LocatePlayerStart(builtSectors, states, player1Start.Value.X, player1Start.Value.Y);

        return new MapData
        {
            Player = new PlayerStartDefinition
            {
                ViewAngle = radians,
                Where = (player1Start.Value.X, player1Start.Value.Y, z),
                Sector = sectorId
            },
            Sectors = builtSectors,
            InitialSectors = states,
            InitialSprites = DoomSpriteConverter.BuildSprites(sprites, builtSectors)
        };
    }

    // a start outside every sector falls back to sector 0 at height 0
    internal static (int Sector, float Height) LocatePlayerStart(
        scoped ReadOnlySpan<MapSector> sectors,
        scoped ReadOnlySpan<SectorState> states, float x, float y)
    {
        return SectorLocator.FindFirst(sectors, new Vector2(x, y)) is { } sector
            ? (sector, states[sectors[sector].StateId].Floor + MapConstants.PlayerHeight)
            : (0, 0);
    }

    internal sealed class LineInfo
    {
        public required bool Left { get; init; }
        public required int? ParentSectorId { get; init; }
        public required int LineDefId { get; init; }
        public required string? UpperTexture { get; init; }
        public required string? MiddleTexture { get; init; }
        public required string? LowerTexture { get; init; }
        public required int XOffsetTop { get; init; }
        public required int YOffsetTop { get; init; }
        public required int XOffsetMid { get; init; }
        public required int YOffsetMid { get; init; }
        public required int XOffsetBottom { get; init; }
        public required int YOffsetBottom { get; init; }
        public required bool LowerUnpegged { get; init; }
        public required bool UpperUnpegged { get; init; }

    }

    public static Dictionary<int, List<LineInfo>> GetSectorToLineDefs(UdmfMapData textMap, int sectors)
    {
        ReadOnlySpan<UdmfLinedef> lineDefs = CollectionsMarshal.AsSpan(textMap.Linedefs);
        ReadOnlySpan<UdmfSidedef> sideDefs = CollectionsMarshal.AsSpan(textMap.Sidedefs);

        var sectorToLineDefs = new Dictionary<int, List<LineInfo>>(sectors);

        for (int i = 0; i < lineDefs.Length; i++)
        {
            UdmfLinedef linedef = lineDefs[i];

            UdmfSidedef? leftDef = linedef.SidedefFront is { } sidedefFront ? sideDefs[sidedefFront] : null;
            UdmfSidedef? rightDef = linedef.SidedefBack is { } sidedefBack ? sideDefs[sidedefBack] : null;

            if (leftDef?.Sector is { } leftSector)
            {
                AddSectorLineDef(leftSector, i, rightDef?.Sector, leftDef, linedef, true);
            }

            if (rightDef?.Sector is { } rightSector)
            {
                AddSectorLineDef(rightSector, i, leftDef?.Sector, rightDef, linedef, false);
            }
        }

        return sectorToLineDefs;

        void AddSectorLineDef(int sectorId, int linedefId, int? parentSectorId, UdmfSidedef sidedef, UdmfLinedef linedef, bool left)
        {
            if (!sectorToLineDefs.TryGetValue(sectorId, out List<LineInfo>? sectorLineDefs))
            {
                sectorLineDefs = [];
                sectorToLineDefs[sectorId] = sectorLineDefs;
            }

            sectorLineDefs.Add(new LineInfo
            {
                Left = !left,
                ParentSectorId = parentSectorId,
                LineDefId = linedefId,
                UpperTexture = sidedef.TextureTop,
                MiddleTexture = sidedef.TextureMiddle,
                LowerTexture = sidedef.TextureBottom,
                XOffsetTop = (int?)sidedef.XOffsetTop ?? sidedef.XOffset ?? 0,
                YOffsetTop = (int?)sidedef.YOffsetTop ?? sidedef.YOffset ?? 0,
                XOffsetMid = (int?)sidedef.XOffsetMid ?? sidedef.XOffset ?? 0,
                YOffsetMid = (int?)sidedef.YOffsetMid ?? sidedef.YOffset ?? 0,
                XOffsetBottom = (int?)sidedef.XOffsetBottom ?? sidedef.XOffset ?? 0,
                YOffsetBottom = (int?)sidedef.YOffsetBottom ?? sidedef.YOffset ?? 0,
                LowerUnpegged = linedef.DontPegBottom,
                UpperUnpegged = linedef.DontPegTop
            });
        }
    }

    public static Dictionary<int, List<LineInfo>> GetSectorToLineDefs(
        scoped Span<Linedef> lineDefs,
        scoped ReadOnlySpan<Sidedef> sideDefs,
        int sectors)
    {
        var sectorToLineDefs = new Dictionary<int, List<LineInfo>>(sectors);

        for (int i = 0; i < lineDefs.Length; i++)
        {
            ref readonly Linedef linedef = ref lineDefs[i];

            Sidedef? leftDef = linedef.HasSideDefLeft ? sideDefs[linedef.SidedefLeft] : null;
            Sidedef? rightDef = linedef.HasSideDefRight ? sideDefs[linedef.SidedefRight] : null;

            if (leftDef is not null)
            {
                AddSectorLineDef(leftDef.Sector, i, rightDef?.Sector, leftDef, linedef, true);
            }

            if (rightDef is not null)
            {
                AddSectorLineDef(rightDef.Sector, i, leftDef?.Sector, rightDef, linedef, false);
            }
        }


        return sectorToLineDefs;

        void AddSectorLineDef(int sectorId, int linedefId, int? parentSectorId, Sidedef sidedef, in Linedef linedef, bool left)
        {
            if (!sectorToLineDefs.TryGetValue(sectorId, out List<LineInfo>? sectorLineDefs))
            {
                sectorLineDefs = [];
                sectorToLineDefs[sectorId] = sectorLineDefs;
            }

            sectorLineDefs.Add(new LineInfo
            {
                Left = !left,
                ParentSectorId = parentSectorId,
                LineDefId = linedefId,
                UpperTexture = sidedef.UpperTextureNullable,
                MiddleTexture = sidedef.MiddleTextureNullable,
                LowerTexture = sidedef.LowerTextureNullable,
                XOffsetTop = sidedef.XOffset,
                YOffsetTop = sidedef.YOffset,
                XOffsetMid = sidedef.XOffset,
                YOffsetMid = sidedef.YOffset,
                XOffsetBottom = sidedef.XOffset,
                YOffsetBottom = sidedef.YOffset,
                LowerUnpegged = (linedef.Flags & LinedefFlags.DontPegBottom) == LinedefFlags.DontPegBottom,
                UpperUnpegged = (linedef.Flags & LinedefFlags.DontPegTop) == LinedefFlags.DontPegTop
            });
        }
    }

    internal static Vector2 ToVector(UdmfVertex vertex)
    {
        return new Vector2(vertex.X, vertex.Y);
    }

    internal static Vector2 ToVector(Vertex vertex)
    {
        return new Vector2(vertex.X, vertex.Y);
    }

    [return: NotNullIfNotNull(nameof(name))]
    internal static TextureInfoBuilder? ToTextureInfo(string? name, int xOffset, int yOffset, bool renderFromBottom, AssetStore assets)
    {
        if (name is null)
        {
            return null;
        }

        return new TextureInfoBuilder
        {
            Texture = assets.GetTexture(name),
            XOffset = xOffset,
            YOffset = yOffset,
            RenderingOptions = renderFromBottom ? TextureRenderingOptions.FromBottom : TextureRenderingOptions.FromTop,
            Alpha = 1f,
            XScale = null,
            YScale = null,
            Palette = 0,
        };
    }

    internal static short ClampSectorShade(short shade)
    {
        return (byte)(shade == 256 ? byte.MaxValue : shade);
    }
}
