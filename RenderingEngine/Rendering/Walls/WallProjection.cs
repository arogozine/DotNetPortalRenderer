using SoftwareRendererModels.RenderState;
using System.Numerics;
using static RenderingEngine.Geometry.SlopeMath;

namespace RenderingEngine.Rendering.Walls;

internal static class WallProjection
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (float CameraRay, float CameraRayIncr, float t1, float d2y, float d2x) CalculateCameraRay(Vector2 r1, Vector2 r2, int width, int wallFromX)
    {
        float cameraWidthIncr = 2.0f / width;
        float rx1 = r1.X;
        float ry1 = r1.Y;
        float d2x = r2.X - rx1;
        float d2y = r2.Y - ry1;
        float t1 = MathF.FusedMultiplyAdd(rx1, d2y, -ry1 * d2x);
        float cameraRay = -1f;
        cameraRay += cameraWidthIncr * wallFromX;

        return (cameraRay, cameraWidthIncr, t1, d2y, d2x);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (float TextureLocation, float FromToYDist) CalculateDistance(
        Vector2 r1,
        float cameraRay,
        float t1, float d2y, float d2x)
    {
        float denominator = MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
        float fromToYDist = t1 / denominator;
        float fromToXDist = fromToYDist * cameraRay;

        float distX = fromToXDist - r1.X;
        float distY = fromToYDist - r1.Y;

        float textureXLocation = MathF.Sqrt(distX * distX + distY * distY);

        return (textureXLocation, fromToYDist);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (float X, float Y) CalculateRayIntersection(float cameraRay, float t1, float d2y, float d2x)
    {
        float denominator = MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
        float fromToYDist = t1 / denominator;
        float fromToXDist = fromToYDist * cameraRay;

        return (fromToXDist, fromToYDist);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (Vector<float> X, Vector<float> Y) CalculateRayIntersection(Vector<float> cameraRay, Vector<float> t1, Vector<float> d2y, Vector<float> d2x)
    {
        Vector<float> denominator = Vector.FusedMultiplyAdd(cameraRay, d2y, -d2x);
        Vector<float> fromToYDist = t1 / denominator;
        Vector<float> fromToXDist = fromToYDist * cameraRay;

        return (fromToXDist, fromToYDist);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float CalculateDistance2(float cameraRay, float t1, float d2y, float d2x)
    {
        float denominator = MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
        float fromToYDist = t1 / denominator;

        return fromToYDist;
    }

    internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo2(
        ReadOnlySpan<RenderableSector> sectors, RenderableWall wall, in WallFrame wallFrame, int wallFromXOffset)
    {
        float wallLengthX = Math.Max(wallFrame.XRight - wallFrame.XLeft, 1); // AI Assisted
        float wallStartY = wallFrame.YLeftCeil;
        float ceilDistIncr = (wallFrame.YRightCeil - wallStartY) / wallLengthX;

        float wallEndY = wallFrame.YLeftFloor;
        float floorDistIncr = (wallFrame.YRightFloor - wallEndY) / wallLengthX;

        float wallStartYSloped = wallFrame.YLeftCeilSloped;
        float ceilDistIncrSloped = (wallFrame.YRightCeilSloped - wallStartYSloped) / wallLengthX;

        float wallEndYSloped = wallFrame.YLeftFloorSloped;
        float floorDistIncrSloped = (wallFrame.YRightFloorSloped - wallEndYSloped) / wallLengthX;


        float? portalFromStartY = null, portalToStartY = null;
        float? portalFromIncr = null, portalToIncr = null;

        RenderableSector sector = wall.Sector;
        RenderableSector? neighborSector = wall.IsPortal ? sectors[wall.Neighbor!.Value] : null;

        bool wallSloped = neighborSector is not null && (sector.Settings.Sloped || neighborSector.Settings.Sloped);

        if (wallSloped)
        {
            float sectorHeight = sector.Ceiling - sector.Floor;

            float portalFromEndY;
            float portalToEndY;

            // starting slope
            {

                (float p_floorZ_a, float p_ceilingZ_a) = CalculateZAtPoint(neighborSector!, wallFrame.C1, wallFrame.NeighborSlopeRef1, wallFrame.NeighborSlopeRef2);
                (float p_floorZ_b, float p_ceilingZ_b) = CalculateZAtPoint(neighborSector!, wallFrame.C2, wallFrame.NeighborSlopeRef1, wallFrame.NeighborSlopeRef2);

                float pixelsPerHeightStart = (wallFrame.YLeftFloor - wallFrame.YLeftCeil) / sectorHeight;
                float pixelsPerHeightEnd = (wallFrame.YRightFloor - wallFrame.YRightCeil) / sectorHeight;

                float ceilOffsetStart = p_ceilingZ_a - sector.Ceiling;
                float floorOffsetStart = p_floorZ_a - sector.Floor;

                float ceilOffsetEnd = p_ceilingZ_b - sector.Ceiling;
                float floorOffsetEnd = p_floorZ_b - sector.Floor;

                float ceilPixelOffsetStart = pixelsPerHeightStart * ceilOffsetStart;
                float floorPixelOffsetStart = pixelsPerHeightStart * floorOffsetStart;

                float ceilPixelOffsetEnd = pixelsPerHeightEnd * ceilOffsetEnd;
                float floorPixelOffsetEnd = pixelsPerHeightEnd * floorOffsetEnd;

                portalFromStartY = wallFrame.YLeftCeil - ceilPixelOffsetStart;
                portalToStartY = wallFrame.YLeftFloor - floorPixelOffsetStart;
                portalFromEndY = wallFrame.YRightCeil - ceilPixelOffsetEnd;
                portalToEndY = wallFrame.YRightFloor - floorPixelOffsetEnd;
            }

            portalFromIncr = (portalFromEndY - portalFromStartY.Value) / wallLengthX;
            portalToIncr = (portalToEndY - portalToStartY.Value) / wallLengthX;

            if (wallFromXOffset != 0)
            {
                portalFromStartY += wallFromXOffset * portalFromIncr;
                portalToStartY += wallFromXOffset * portalToIncr;
            }

        }

        if (wallFromXOffset != 0)
        {
            wallEndYSloped += wallFromXOffset * floorDistIncrSloped;
            wallStartYSloped += wallFromXOffset * ceilDistIncrSloped;
        }

        if (wallFromXOffset != 0)
        {
            wallEndY += wallFromXOffset * floorDistIncr;
            wallStartY += wallFromXOffset * ceilDistIncr;
        }

        return new RenderablePlaneInfo
        {
            WallStartY = wallStartY,
            WallEndY = wallEndY,
            CeilDistIncr = ceilDistIncr,
            FloorDistIncr = floorDistIncr,

            WallStartYSloped = wallStartYSloped,
            WallEndYSloped = wallEndYSloped,
            CeilDistIncrSloped = ceilDistIncrSloped,
            FloorDistIncrSloped = floorDistIncrSloped,


            PortalStartY = portalFromStartY,
            PortalEndY = portalToStartY,
            PortalStartIncr = portalFromIncr,
            PortalEndIncr = portalToIncr
        };
    }

    internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo(in WallFrame wallFrame, int wallFromXOffset, float scale)
    {
        float wallLengthX = Math.Max(wallFrame.XRight - wallFrame.XLeft, 1); // AI Assisted
        float wallStartY = wallFrame.YLeftCeil * scale;
        float ceilDistIncr = (wallFrame.YRightCeil * scale - wallStartY) / wallLengthX;

        float wallEndY = wallFrame.YLeftFloor * scale;
        float floorDistIncr = (wallFrame.YRightFloor * scale - wallEndY) / wallLengthX;

        if (wallFromXOffset != 0)
        {
            wallEndY += wallFromXOffset * floorDistIncr;
            wallStartY += wallFromXOffset * ceilDistIncr;
        }

        return new RenderablePlaneInfo
        {
            WallStartY = wallStartY,
            WallEndY = wallEndY,
            CeilDistIncr = ceilDistIncr,
            FloorDistIncr = floorDistIncr,
            FloorDistIncrSloped = 0,
            CeilDistIncrSloped = 0,
            WallStartYSloped = 0,
            WallEndYSloped = 0
        };
    }

    internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo(in WallFrame wallFrame, int wallFromXOffset)
    {
        float wallLengthX = Math.Max(wallFrame.XRight - wallFrame.XLeft, 1); // AI Assisted
        float wallStartY = wallFrame.YLeftCeil;
        float ceilDistIncr = (wallFrame.YRightCeil - wallStartY) / wallLengthX;

        float wallEndY = wallFrame.YLeftFloor;
        float floorDistIncr = (wallFrame.YRightFloor - wallEndY) / wallLengthX;

        if (wallFromXOffset != 0)
        {
            wallEndY += wallFromXOffset * floorDistIncr;
            wallStartY += wallFromXOffset * ceilDistIncr;
        }

        return new RenderablePlaneInfo
        {
            WallStartY = wallStartY,
            WallEndY = wallEndY,
            CeilDistIncr = ceilDistIncr,
            FloorDistIncr = floorDistIncr,
            FloorDistIncrSloped = 0,
            CeilDistIncrSloped = 0,
            WallStartYSloped = 0,
            WallEndYSloped = 0
        };
    }

    internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo(in SpriteFrame sprite, int wallFromXOffset)
    {
        float wallLengthX = sprite.XRight - sprite.XLeft;
        float wallStartY = sprite.YLeftCeil;
        float ceilDistIncr = (sprite.YRightCeil - wallStartY) / wallLengthX;

        float wallEndY = sprite.YLeftFloor;
        float floorDistIncr = (sprite.YRightFloor - wallEndY) / wallLengthX;

        if (wallFromXOffset != 0)
        {
            wallEndY += wallFromXOffset * floorDistIncr;
            wallStartY += wallFromXOffset * ceilDistIncr;
        }

        return new RenderablePlaneInfo
        {
            WallStartY = wallStartY,
            WallEndY = wallEndY,
            CeilDistIncr = ceilDistIncr,
            FloorDistIncr = floorDistIncr,
            WallStartYSloped = 0,
            WallEndYSloped = 0,
            CeilDistIncrSloped = 0,
            FloorDistIncrSloped = 0
        };
    }

    internal static bool CalculatePlaneIntersectionsForWall(int width, float xLeft, float xRight, ref float rx1, ref float ry1, ref float rx2, ref float ry2)
    {
        // Nothing To Render
        if (float.ConvertToIntegerNative<int>(xLeft) == float.ConvertToIntegerNative<int>(xRight))
        {
            return false;
        }

        ProjectEndpointsToColumns(width, xLeft, xRight, ref rx1, ref ry1, ref rx2, ref ry2);

        return true;
    }

    // AI Assisted: moves each endpoint along the wall to where the ray of its screen column crosses it
    internal static void ProjectEndpointsToColumns(int width, float xLeft, float xRight, ref float rx1, ref float ry1, ref float rx2, ref float ry2)
    {
        float cameraWidthIncr = 2.0f / width;

        float d2x = rx2 - rx1;
        float d2y = ry2 - ry1;

        float rayDirLeft = MathF.FusedMultiplyAdd(cameraWidthIncr, xLeft, -1f);
        float rayDirRight = MathF.FusedMultiplyAdd(cameraWidthIncr, xRight, -1f);

        bool intersectsL = TryGetSegmentIntersectionZero2(rayDirLeft, rx1, ry1, d2x, d2y,
            out float xDistanceL, out float yDistanceL);

        bool intersectsR = TryGetSegmentIntersectionZero2(rayDirRight, rx2, ry2, -d2x, -d2y,
            out float xDistanceR, out float yDistanceR);

        if (intersectsL && intersectsR)
        {
            rx1 = xDistanceL;
            ry1 = yDistanceL;

            rx2 = xDistanceR;
            ry2 = yDistanceR;
        }
        else if (intersectsL)
        {
            rx1 = xDistanceL;
            ry1 = yDistanceL;
        }
        else if (intersectsR)
        {
            rx2 = xDistanceR;
            ry2 = yDistanceR;
        }

    }
}
