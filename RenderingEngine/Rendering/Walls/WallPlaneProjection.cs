using SoftwareRendererModels.Map;
using System.Numerics;
using System.Runtime.Intrinsics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>projects a rotated wall onto the screen columns and rows</summary>
internal sealed class WallPlaneProjection
{
    private readonly int _width;
    private readonly int _height;
    private readonly float _scale;
    private readonly float _halfWidth;
    private readonly float _halfHeight;
    private readonly WallFrameBuffer _frames;

    public WallPlaneProjection(int width, int height, WallFrameBuffer frames)
    {
        _width = width;
        _height = height;
        _scale = width * -EngineConstants.HeightToWidthRatio;
        _halfWidth = width / 2f;
        _halfHeight = height / 2f;
        _frames = frames;
    }

    /// <param name="sector">the state of the sector of the wall</param>
    public void CalculateWallPlane(MapWall wall, in SectorState sector, ref WallFrame wallFrame, float pz, float yaw)
    {
        // calculate the x, y for the wall on the screen for both points
        float rx1 = wallFrame.R1.X;
        float ry1 = wallFrame.R1.Y;
        float rx2 = wallFrame.R2.X;
        float ry2 = wallFrame.R2.Y;

        Vector2 xProjV = new Vector2(_halfWidth) - new Vector2(rx1, rx2) / new Vector2(ry1, ry2) * _scale;
        float xLeft = xProjV.X;
        float xRight = xProjV.Y;

        wallFrame.IntersectsView = false;

        // part of the wall is in the back
        if (ry1 <= 0f || ry2 <= 0f)
        {
            float d2x = rx2 - rx1;
            float d2y = ry2 - ry1;

            bool intersectsL = SlopeMath.TryGetSegmentIntersectionZero2(-EngineConstants.CameraPlaneX, rx1, ry1, d2x, d2y,
                out float xDistanceL, out float yDistanceL);

            bool intersectsR = SlopeMath.TryGetSegmentIntersectionZero2(EngineConstants.CameraPlaneX, rx2, ry2, -d2x, -d2y,
                out float xDistanceR, out float yDistanceR);

            if (intersectsL && intersectsR)
            {
                rx1 = xDistanceL;
                ry1 = yDistanceL;

                rx2 = xDistanceR;
                ry2 = yDistanceR;

                xLeft = 0;
                xRight = _width - 1;

                wallFrame.IntersectsView = true;
            }
            else if (intersectsL || intersectsR)
            {
                float xDistance = intersectsL ? xDistanceL : xDistanceR;
                float yDistance = intersectsL ? yDistanceL : yDistanceR;

                if (ry1 <= 0f)
                {
                    rx1 = xDistance;
                    ry1 = yDistance;
                    xLeft = _halfWidth - rx1 / ry1 * _scale;
                }
                else
                {
                    rx2 = xDistance;
                    ry2 = yDistance;
                    xRight = _halfWidth - rx2 / ry2 * _scale;
                }

            }
            else
            {
                // despite one the wall going behind the player's view
                // player's view doesn't intersect at corners
                // we assume wall can't be drawn
                wallFrame.IntersectsView = false;
                return;
            }
        }

        Clamp(ref xLeft, ref xRight);

        if (xLeft >= xRight)
        {
            wallFrame.IntersectsView = false;
            return;
        }

        // a wall owns the columns whose ray crosses it (xLeft <= column < xRight),
        // so walls that share a vertex never claim the same column
        int xLeftInt = float.ConvertToIntegerNative<int>(MathF.Ceiling(xLeft));
        int xRightInt = xRight >= _width - 1f ? _width - 1 : float.ConvertToIntegerNative<int>(MathF.Ceiling(xRight)) - 1;

        if (xRightInt < xLeftInt)
        {
            wallFrame.IntersectsView = false;
            return;
        }

        wallFrame.IntersectsView = true;
        WallProjection.ProjectEndpointsToColumns(_width, xLeftInt, xRightInt, ref rx1, ref ry1, ref rx2, ref ry2);

        wallFrame.C1 = new(rx1, ry1);
        wallFrame.C2 = new(rx2, ry2);
        wallFrame.AvgDepth = (ry1 + ry2) * 0.5f;

        wallFrame.XLeft = xLeftInt;
        wallFrame.XRight = xRightInt;

        float sectorCeil = sector.Ceiling - pz;
        float sectorFloor = sector.Floor - pz;

        // pack (ceil/ry1, floor/ry1, ceil/ry2, floor/ry2) into one SIMD divide
        Vector4 denomV = new(ry1, ry1, ry2, ry2);
        Vector4 halfHeightV = new(_halfHeight);
        Vector4 heightV = new(_height);
        Vector4 yawV = new(yaw);

        Vector4 flatNumeratorV = new(sectorCeil, sectorFloor, sectorCeil, sectorFloor);
        Vector4 flatPlaneV = halfHeightV - (flatNumeratorV / denomV - yawV) * heightV;

        Vector128<int> xyzwV = Vector128.ConvertToInt32Native(flatPlaneV.AsVector128());

        wallFrame.YLeftCeil = xyzwV[0];
        wallFrame.YLeftFloor = xyzwV[1];
        wallFrame.YRightCeil = xyzwV[2];
        wallFrame.YRightFloor = xyzwV[3];

        // a sector with no floor/ceiling slope produces a sloped plane identical to the flat one.
        bool sectorSloped = sector.FloorSlope.HasValue || sector.CeilingSlope.HasValue;

        if (sectorSloped)
        {
            (float yFloorA, float yCeilA, float yFloorB, float yCeilB) = ViewSlopeMath.CalculateSlopedFloorCeiling(wall.Sector, in sector, wall, _frames);

            Vector4 slopedNumeratorV = new(yCeilA - pz, yFloorA - pz, yCeilB - pz, yFloorB - pz);
            Vector4 slopedPlaneV = halfHeightV - (slopedNumeratorV / denomV - yawV) * heightV;

            xyzwV = Vector128.ConvertToInt32Native(slopedPlaneV.AsVector128());

            wallFrame.YLeftCeilSloped = xyzwV[0];
            wallFrame.YLeftFloorSloped = xyzwV[1];
            wallFrame.YRightCeilSloped = xyzwV[2];
            wallFrame.YRightFloorSloped = xyzwV[3];
        }
        else
        {
            wallFrame.YLeftCeilSloped = wallFrame.YLeftCeil;
            wallFrame.YLeftFloorSloped = wallFrame.YLeftFloor;
            wallFrame.YRightCeilSloped = wallFrame.YRightCeil;
            wallFrame.YRightFloorSloped = wallFrame.YRightFloor;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Clamp(ref float xLeft, ref float xRight)
        {
            xLeft = Math.Clamp(xLeft, 0f, _width - 1f);
            xRight = Math.Clamp(xRight, 0f, _width - 1f);
        }
    }
}
