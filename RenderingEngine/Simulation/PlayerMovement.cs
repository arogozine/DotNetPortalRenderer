using SoftwareRendererModels.FixedState;
using SoftwareRendererModels;
using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;

namespace RenderingEngine.Simulation;

// AI Assisted
internal static class PlayerMovement
{
    public static void MovePlayer(PlayerState player, RenderableMap renderableMap, float dx, float dy)
    {
        var sectors = renderableMap.Sectors;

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

        RenderableFloorSprite? floorSprite = CheckForFloorSpriteFloor(x, y, z, renderableMap);

        if (floorSprite is { })
        {
            player.Sector = sectorId.Value;
            RenderableSector sector = sectors[floorSprite.SectorId];
            float sectorFloor = sector.Floor;

            z = sectorFloor + floorSprite.Height + MapConstants.PlayerHeight;
            player.Where = (x, y, z);

            return;
        }

        if (oldSectorId == sectorId.Value)
        {
            z = SnapPlayerZ(x, y, z, sectors[player.Sector]);
        }
        else
        {
            player.Sector = sectorId.Value;
            RenderableSector newSector = sectors[sectorId.Value];

            (z, _) = SlopeMath.CalculateZAtPoint(newSector, new Vector2(x, y));
            z += MapConstants.PlayerHeight;
        }

        player.Where = (x, y, z);
    }

    private static RenderableFloorSprite? CheckForFloorSpriteFloor(
        float x, float y, float z, RenderableMap renderableMap)
    {
        Vector2 location = new(x, y);

        ReadOnlySpan<RenderableSprite> sprites = renderableMap.Sprites;
        ReadOnlySpan<RenderableSector> sectors = renderableMap.Sectors;

        for (int i = 0; i < sprites.Length; i++)
        {
            RenderableSprite sprite = sprites[i];

            if (sprite is RenderableFloorSprite floorSprite)
            {
                float spriteZ = sectors[sprite.SectorId].Floor + sprite.Height;

                if (z >= spriteZ && Geometry2D.IsPointInPolygon(floorSprite, location))
                {
                    return floorSprite;
                }
            }
        }

        return null;
    }

    private static float SnapPlayerZ(float x, float y, float z, RenderableSector sector)
    {
        (float sectorFloor, _) = SlopeMath.CalculateZAtPoint(sector, new Vector2(x, y));

        if (z < sectorFloor || sector.Settings.Sloped)
        {
            return MapConstants.PlayerHeight + sectorFloor;
        }

        return z;
    }

    public static int? GetNewSector(PlayerState player, ReadOnlySpan<RenderableSector> sectors, float dx, float dy)
    {
        Vector2 oldLocation = new(player.Where.X, player.Where.Y);
        Vector2 newLocation = new(player.Where.X + dx, player.Where.Y + dy);

        RenderableSector startSector = sectors[player.Sector];

        // prevent moving across solid lines
        if (dx != 0 || dy != 0)
        {
            foreach (RenderableWall w in startSector.Walls)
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
