using SoftwareRendererModels.Map;
using SoftwareRendererModels;
using SoftwareRendererModels.Geometry;
using System.Numerics;
using RenderingEngine.Geometry;

namespace RenderingEngine.Simulation;

// AI Assisted
internal static class PlayerMovement
{
    public static void MovePlayer(PlayerState player, MapData map, float dx, float dy)
    {
        MapSector[] sectors = map.Sectors;
        ReadOnlySpan<SectorState> states = map.InitialSectors;

        int oldSectorId = player.Sector;
        int? sectorId = GetNewSector(player, sectors, dx, dy);

        // prevent moving outside map
        if (sectorId is null)
        {
            return;
        }

        (float x, float y, float z) = player.Where;

        x += dx;
        y += dy;

        if (FindFloorSprite(x, y, z, map) is { } spriteZ)
        {
            player.Sector = sectorId.Value;
            player.Where = (x, y, spriteZ + MapConstants.PlayerHeight);

            return;
        }

        if (oldSectorId == sectorId.Value)
        {
            MapSector sector = sectors[player.Sector];
            z = SnapPlayerZ(x, y, z, sector, in states[sector.StateId]);
        }
        else
        {
            player.Sector = sectorId.Value;
            MapSector newSector = sectors[sectorId.Value];

            (z, _) = SlopeMath.CalculateZAtPoint(newSector, in states[newSector.StateId], new Vector2(x, y));
            z += MapConstants.PlayerHeight;
        }

        player.Where = (x, y, z);
    }

    /// <summary>the height of the first floor sprite that is under the player, if there is one</summary>
    private static float? FindFloorSprite(float x, float y, float z, MapData map)
    {
        Vector2 location = new(x, y);

        ReadOnlySpan<SpriteState> sprites = map.InitialSprites;

        for (int i = 0; i < sprites.Length; i++)
        {
            ref readonly SpriteState sprite = ref sprites[i];

            if (sprite is { Visible: true, Sprite: MapFloorSprite floorSprite })
            {
                float spriteZ = map.InitialSectors[map.Sectors[sprite.SectorId].StateId].Floor + sprite.Height;

                if (z >= spriteZ && Geometry2D.IsPointInPolygon(floorSprite, sprite.Offset, location))
                {
                    return spriteZ;
                }
            }
        }

        return null;
    }

    private static float SnapPlayerZ(float x, float y, float z, MapSector sector, in SectorState state)
    {
        (float sectorFloor, _) = SlopeMath.CalculateZAtPoint(sector, in state, new Vector2(x, y));

        if (z < sectorFloor || state.Settings.Sloped)
        {
            return MapConstants.PlayerHeight + sectorFloor;
        }

        return z;
    }

    public static int? GetNewSector(PlayerState player, ReadOnlySpan<MapSector> sectors, float dx, float dy)
    {
        Vector2 oldLocation = new(player.Where.X, player.Where.Y);
        Vector2 newLocation = new(player.Where.X + dx, player.Where.Y + dy);

        MapSector startSector = sectors[player.Sector];

        // prevent moving across solid lines
        if (dx != 0 || dy != 0)
        {
            foreach (MapWall w in startSector.Walls)
            {
                if (w.IsPortal && (w.Traversable && !w.IsMirror))
                {
                    continue;
                }

                if (Geometry2D.DoSegmentsIntersect(oldLocation, newLocation, w.PointA, w.PointB))
                {
                    return null;
                }
            }
        }

        return SectorLocator.FindConnected(sectors, player.Sector, newLocation);
    }
}
