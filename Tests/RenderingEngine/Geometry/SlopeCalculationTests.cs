using BuildAssetLoader.Map;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Geometry;
using Loading.Build;
using Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using static RenderingEngine.Geometry.SlopeMath;
using static RenderingEngine.Rendering.ViewSlopeMath;
using Tests.RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Geometry;

// AI Assisted
public class SlopeCalculationTests
{
    private readonly WallFrameBuffer _walls = new();

    [Fact]
    public void CalculateZAtPoint_MatchesUpperOrLowerSectorHeightsAtSharedWallsAndInterpolatesAcrossSlopedWall()
    {
        ((MapSector slopedSector, SectorState slopedState), (MapSector upperSector, SectorState upperState)) = Setup();

        var wallZero = slopedSector.Walls[0];
        _walls.For(wallZero).C1 = _walls.For(wallZero).R1 = wallZero.PointA;
        _walls.For(wallZero).C2 = _walls.For(wallZero).R2 = wallZero.PointB;
        _walls.For(wallZero).AvgDepth = (_walls.For(wallZero).C1.Y + _walls.For(wallZero).C2.Y) * 0.5f;

        var wallZero2 = slopedSector.Walls[0];
        _walls.For(wallZero2).C1 = _walls.For(wallZero2).R1 = wallZero2.PointA;
        _walls.For(wallZero2).C2 = _walls.For(wallZero2).R2 = wallZero2.PointB;
        _walls.For(wallZero2).AvgDepth = (_walls.For(wallZero2).C1.Y + _walls.For(wallZero2).C2.Y) * 0.5f;

        var lowerCeilHeight = slopedState.Ceiling;
        var lowerFloorHeight = slopedState.Floor;

        var upperCeilHeight = upperState.Ceiling;
        var upperFloorHeight = upperState.Floor;

        Assert.True(slopedState.Floor < upperState.Floor);

        // at highest wall, slope calculation for slope sector matches the value for upper sector
        {
            MapWall touchingWall = slopedSector.Walls.Single(x => x.Neighbor == upperSector.Id);
            Vector2 pointA = touchingWall.PointA;
            Vector2 pointB = touchingWall.PointB;

            _walls.For(touchingWall).C1 = touchingWall.PointA;
            _walls.For(touchingWall).C2 = touchingWall.PointB;
            _walls.For(touchingWall).R1 = touchingWall.PointA;
            _walls.For(touchingWall).R2 = touchingWall.PointB;
            _walls.For(touchingWall).AvgDepth = (_walls.For(touchingWall).C1.Y + _walls.For(touchingWall).C2.Y) * 0.5f;
            _walls.For(touchingWall).XLeft = 10;
            _walls.For(touchingWall).XRight = 110;

            (float FloorZA, float CeilingZA) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pointA, _walls);
            (float FloorZB, float CeilingZB) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pointB, _walls);

            Assert.Equal(CeilingZB, CeilingZA);
            Assert.Equal(upperCeilHeight, CeilingZA);
            Assert.Equal(float.Ceiling(FloorZA), float.Ceiling(FloorZB));
            Assert.Equal(upperFloorHeight, float.Ceiling(FloorZB));


            SlopeMath.FloorCeilSlope test = CalculateFloorCeilingSlope(slopedSector, in slopedState, touchingWall, 0, false);
            Assert.Equal(0, test.CeilZIncrement);
            Assert.Equal(0, test.FloorZIncrement);
            Assert.Equal(upperFloorHeight, float.Ceiling(test.FloorZ));
            Assert.Equal(lowerCeilHeight, float.Ceiling(test.CeilZ));


            (float floorZ_a, float ceilingZ_a, float floorZ_b, float ceilingZ_b) = ViewSlopeMath.CalculateSlopedFloorCeiling(slopedSector, in slopedState, touchingWall, _walls);
            Assert.Equal(floorZ_a, floorZ_b);
            Assert.Equal(ceilingZ_a, ceilingZ_b);

            Assert.Equal(upperFloorHeight, float.Ceiling(floorZ_a));
            Assert.Equal(upperFloorHeight, float.Ceiling(floorZ_b));
            Assert.Equal(lowerCeilHeight, float.Ceiling(ceilingZ_a));
            Assert.Equal(lowerCeilHeight, float.Ceiling(ceilingZ_b));
        }

        // at lowest wall, slope calculation for slope sector matches starting slope 
        {
            MapWall touchingWall = slopedSector.Walls.Single(x => x.Neighbor == 11);
            Vector2 pointA = touchingWall.PointA;
            Vector2 pointB = touchingWall.PointB;

            _walls.For(touchingWall).C1 = touchingWall.PointA;
            _walls.For(touchingWall).C2 = touchingWall.PointB;
            _walls.For(touchingWall).R1 = touchingWall.PointA;
            _walls.For(touchingWall).R2 = touchingWall.PointB;
            _walls.For(touchingWall).AvgDepth = (_walls.For(touchingWall).C1.Y + _walls.For(touchingWall).C2.Y) * 0.5f;
            _walls.For(touchingWall).XLeft = 10;
            _walls.For(touchingWall).XRight = 110;

            (float FloorZA, float CeilingZA) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pointA, _walls);
            (float FloorZB, float CeilingZB) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pointB, _walls);

            Assert.Equal(CeilingZB, CeilingZA);
            Assert.Equal(lowerCeilHeight, CeilingZA);
            Assert.Equal(float.Ceiling(FloorZA), float.Ceiling(FloorZB));
            Assert.Equal(lowerFloorHeight, float.Ceiling(FloorZB));

            SlopeMath.FloorCeilSlope test = CalculateFloorCeilingSlope(slopedSector, in slopedState, touchingWall, 0, false);
            Assert.Equal(0, test.CeilZIncrement);
            Assert.Equal(0, test.FloorZIncrement);
            Assert.Equal(lowerFloorHeight, float.Ceiling(test.FloorZ));
            Assert.Equal(lowerCeilHeight, float.Ceiling(test.CeilZ));

            (float floorZ_a, float ceilingZ_a, float floorZ_b, float ceilingZ_b) = ViewSlopeMath.CalculateSlopedFloorCeiling(slopedSector, in slopedState, touchingWall, _walls);
            Assert.Equal(lowerFloorHeight, float.Ceiling(floorZ_a));
            Assert.Equal(lowerFloorHeight, float.Ceiling(floorZ_b));
            Assert.Equal(lowerCeilHeight, float.Ceiling(ceilingZ_a));
            Assert.Equal(lowerCeilHeight, float.Ceiling(ceilingZ_b));
        }

        {
            MapWall slopedWall = slopedSector.Walls.Single(x => x.Id == 52);

            Vector2 pointA = slopedWall.PointA;
            Vector2 pointB = slopedWall.PointB;

            _walls.For(slopedWall).C1 = slopedWall.PointA;
            _walls.For(slopedWall).C2 = slopedWall.PointB;
            _walls.For(slopedWall).AvgDepth = (_walls.For(slopedWall).C1.Y + _walls.For(slopedWall).C2.Y) * 0.5f;
            _walls.For(slopedWall).XLeft = 10;
            _walls.For(slopedWall).XRight = 110;

            (float FloorZA, float CeilingZA) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pointA, _walls);
            (float FloorZB, float CeilingZB) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pointB, _walls);

            Assert.Equal(CeilingZB, CeilingZA);
            Assert.Equal(lowerCeilHeight, CeilingZA);
            Assert.NotEqual(float.Ceiling(FloorZA), float.Ceiling(FloorZB));
            Assert.Equal(upperFloorHeight, float.Ceiling(FloorZB));
            Assert.Equal(lowerFloorHeight, float.Ceiling(FloorZA));

            var test = CalculateFloorCeilingSlope(slopedSector, in slopedState, slopedWall, 0, false);
            Assert.Equal(0, test.CeilZIncrement);
            Assert.NotEqual(0, test.FloorZIncrement);
            Assert.Equal(lowerFloorHeight, float.Ceiling(test.FloorZ));
            Assert.Equal(lowerCeilHeight, float.Ceiling(test.CeilZ));

            float floorZUpper = test.FloorZ + test.FloorZIncrement * (_walls.For(slopedWall).XRight - _walls.For(slopedWall).XLeft);
            Assert.Equal(upperFloorHeight, float.Ceiling(floorZUpper));

            (float floorZ_a, float ceilingZ_a, float floorZ_b, float ceilingZ_b) = ViewSlopeMath.CalculateSlopedFloorCeiling(slopedSector, in slopedState, slopedWall, _walls);
            Assert.NotEqual(floorZ_a, floorZ_b);
            Assert.Equal(lowerCeilHeight, float.Ceiling(ceilingZ_a));
            Assert.Equal(lowerCeilHeight, float.Ceiling(ceilingZ_b));
        }
    }

    [Fact]
    public void CalculateZAtPoint_AgreesForPointsSharingTheSameWallEndpoint()
    {
        (MapSector slopedSector, SectorState slopedState) = SetupSloped();

        float ceilZ = slopedState.Ceiling;
        float floorZ = slopedState.Floor;

        // 6208
        Vector2 pt1 = slopedSector.Walls[0].PointA;
        Vector2 pt2 = slopedSector.Walls[1].PointA;
        // 5792
        Vector2 pt3 = slopedSector.Walls[2].PointA;
        Vector2 pt4 = slopedSector.Walls[3].PointA;

        (float floorz1, float ceilingz1) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pt1, _walls);
        (float floorz2, float ceilingz2) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pt2, _walls);

        Assert.Equal(floorz1, floorz2);
        Assert.Equal(ceilingz1, ceilingz2);
        Assert.Equal(floorz1, ceilZ);
        Assert.Equal(ceilingz1, floorZ);

        (float floorz3, float ceilingz3) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pt3, _walls);
        (float floorz4, float ceilingz4) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, pt4, _walls);

        Assert.Equal(floorz3, floorz4);
        Assert.Equal(ceilingz3, ceilingz4);
    }

    [Fact]
    public void CalculateZAtPoint_ZeroLengthReferenceWall_ReturnsUnslopedHeights()
    {
        (MapSector slopedSector, SectorState slopedState) = SetupSloped();
        MapWall firstWall = slopedSector.Walls[0];
        _walls.For(firstWall).R1 = _walls.For(firstWall).R2 = firstWall.PointA;

        (float floorZ, float ceilingZ) = ViewSlopeMath.CalculateZAtRotatedPoint(slopedSector, in slopedState, firstWall.PointA + Vector2.One, _walls);

        Assert.Equal(slopedState.Floor, floorZ);
        Assert.Equal(slopedState.Ceiling, ceilingZ);
    }

    internal static (MapSector Sector, SectorState State) SetupSloped()
    {
        SectorType sector308 = new SectorType(
            ceilingHeiNum: 2560,
            ceilingPal: 0,
            ceilingPicNum: 815,
            ceilingShade: 23,
            ceilingStat: Stat.Sloped | Stat.DoubleSmooshiness | Stat.AlignTexture,
            ceilingXPanning: 0,
            ceilingYPanning: 0,
            ceilingZ: -113664,
            extra: -1,
            filler: 0,
            floorHeiNum: 2560,
            floorPal: 0,
            floorPicNum: 815,
            floorShade: 23,
            floorStat: Stat.Sloped | Stat.DoubleSmooshiness | Stat.AlignTexture,
            floorXPanning: 0,
            floorYPanning: 0,
            floorZ: -113664,
            hiTag: 0,
            loTag: 0,
            visibility: 0,
            wallNum: 4,
            wallPtr: 2025
        );

        WallType wall2025 = new WallType(
            cStat: WallCStat.AlignPictureOnBottom | WallCStat.XFlipped,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: -1,
            nextWall: -1,
            overPicNum: 0,
            pal: 0,
            picNum: 750,
            point2: 2026,
            shade: 6,
            x: 34304,
            xPanning: 0,
            xRepeat: 9,
            y: -49664,
            yPanning: 0,
            yRepeat: 18
        );

        WallType wall2026 = new WallType(
            cStat: WallCStat.AlignPictureOnBottom | WallCStat.XFlipped,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: -1,
            nextWall: -1,
            overPicNum: 0,
            pal: 0,
            picNum: 750,
            point2: 2027,
            shade: 6,
            x: 34816,
            xPanning: 0,
            xRepeat: 58,
            y: -49664,
            yPanning: 0,
            yRepeat: 18
        );

        WallType wall2027 = new WallType(
            cStat: WallCStat.AlignPictureOnBottom | WallCStat.XFlipped,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: -1,
            nextWall: -1,
            overPicNum: 0,
            pal: 0,
            picNum: 750,
            point2: 2028,
            shade: 6,
            x: 34816,
            xPanning: 0,
            xRepeat: 9,
            y: -46336,
            yPanning: 0,
            yRepeat: 18
        );

        WallType wall2028 = new WallType(
            cStat: default,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: 307,
            nextWall: 2024,
            overPicNum: 0,
            pal: 0,
            picNum: 3387,
            point2: 2025,
            shade: 20,
            x: 34304,
            xPanning: 0,
            xRepeat: 26,
            y: -46336,
            yPanning: 246,
            yRepeat: 8
        );


        SectorBuilder slopedSector = BuildMapConverter.ParseSectorType(10, in sector308, new AssetStore());
        slopedSector.Walls.Add(ParseWallType(2025, 2025, in wall2025, in wall2026, in wall2026));
        slopedSector.Walls.Add(ParseWallType(2026, 2026, in wall2026, in wall2027, in wall2027));
        slopedSector.Walls.Add(ParseWallType(2027, 2027, in wall2027, in wall2028, in wall2028));
        slopedSector.Walls.Add(ParseWallType(2028, 2028, in wall2028, in wall2025, in wall2025));

        return TestSectors.Build(slopedSector);
    }

    internal static ((MapSector Sector, SectorState State) Sloped, (MapSector Sector, SectorState State) Upper) Setup()
    {
        SectorType sector10 = new SectorType(
            ceilingHeiNum: 0,
            ceilingPal: 0,
            ceilingPicNum: 89,
            ceilingShade: 9,
            ceilingStat: Stat.Parallaxing,
            ceilingXPanning: 0,
            ceilingYPanning: 0,
            ceilingZ: -113664,
            extra: -1,
            filler: 0,
            floorHeiNum: 0,
            floorPal: 0,
            floorPicNum: 876,
            floorShade: 8,
            floorStat: Stat.SwapXy | Stat.DoubleSmooshiness | Stat.XFlip,
            floorXPanning: 0,
            floorYPanning: 0,
            floorZ: -26624,
            hiTag: 0,
            loTag: 0,
            visibility: 240,
            wallNum: 5,
            wallPtr: 41
        );

        SectorType sector12 = new SectorType(
            ceilingHeiNum: 0,
            ceilingPal: 0,
            ceilingPicNum: 89,
            ceilingShade: 9,
            ceilingStat: Stat.Parallaxing,
            ceilingXPanning: 0,
            ceilingYPanning: 0,
            ceilingZ: -113664,
            extra: -1,
            filler: 0,
            floorHeiNum: -1243,
            floorPal: 0,
            floorPicNum: 876,
            floorShade: 11,
            floorStat: Stat.Sloped | Stat.SwapXy | Stat.DoubleSmooshiness | Stat.XFlip,
            floorXPanning: 0,
            floorYPanning: 0,
            floorZ: -9216,
            hiTag: 0,
            loTag: 0,
            visibility: 240,
            wallNum: 6,
            wallPtr: 51);

        WallType wall51 = new WallType(
            cStat: default,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: 11,
            nextWall: 50,
            overPicNum: 0,
            pal: 0,
            picNum: 745,
            point2: 52,
            shade: 7,
            x: 29184,
            xPanning: 0,
            xRepeat: 14,
            y: -33024,
            yPanning: 0,
            yRepeat: 8
        );

        WallType wall52 = new WallType(
            cStat: default,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: -1,
            nextWall: -1,
            overPicNum: 0,
            pal: 0,
            picNum: 746,
            point2: 53,
            shade: 16,
            x: 29184,
            xPanning: 1,
            xRepeat: 24,
            y: -35072,
            yPanning: 0,
            yRepeat: 8
        );

        WallType wall53 = new WallType(
            cStat: default,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: 10,
            nextWall: 45,
            overPicNum: 0,
            pal: 0,
            picNum: 745,
            point2: 54,
            shade: 7,
            x: 32768,
            xPanning: 0,
            xRepeat: 10,
            y: -35072,
            yPanning: 0,
            yRepeat: 8
        );

        WallType wall54 = new WallType(
            cStat: default,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: 129,
            nextWall: 816,
            overPicNum: 0,
            pal: 0,
            picNum: 3387,
            point2: 55,
            shade: 12,
            x: 32768,
            xPanning: 24,
            xRepeat: 1,
            y: -33024,
            yPanning: 0,
            yRepeat: 8
        );

        WallType wall55 = new WallType(
            cStat: default,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: -1,
            nextWall: -1,
            overPicNum: 0,
            pal: 0,
            picNum: 745,
            point2: 56,
            shade: -4,
            x: 32640,
            xPanning: 24,
            xRepeat: 4,
            y: -33024,
            yPanning: 0,
            yRepeat: 8
        );

        WallType wall56 = new WallType(
            cStat: default,
            extra: -1,
            hiTag: 0,
            loTag: 0,
            nextSector: 270,
            nextWall: 1727,
            overPicNum: 0,
            pal: 0,
            picNum: 746,
            point2: 51,
            shade: 2,
            x: 32128,
            xPanning: 24,
            xRepeat: 23,
            y: -33024,
            yPanning: 0,
            yRepeat: 8
        );

        SectorBuilder upperSector = BuildMapConverter.ParseSectorType(10, in sector10, new AssetStore());
        SectorBuilder slopedSector = BuildMapConverter.ParseSectorType(12, in sector12, new AssetStore());

        slopedSector.Walls.Add(ParseWallType(51, 51, in wall51, in wall52, in wall52));
        slopedSector.Walls.Add(ParseWallType(52, 52, in wall52, in wall53, in wall53));
        slopedSector.Walls.Add(ParseWallType(53, 53, in wall53, in wall54, in wall54));
        slopedSector.Walls.Add(ParseWallType(54, 54, in wall54, in wall55, in wall55));
        slopedSector.Walls.Add(ParseWallType(55, 55, in wall55, in wall56, in wall56));
        slopedSector.Walls.Add(ParseWallType(56, 51, in wall56, in wall51, in wall51));

        return (TestSectors.Build(slopedSector), TestSectors.Build(upperSector));
    }

    internal static LineBuilder ParseWallType(int index, int j, in WallType wall, in WallType nextWall, in WallType point2Wall)
    {
        return new LineBuilder
        {
            Id = index,
            PointA = BuildMapConverter.GetPoint(in wall),
            PointB = BuildMapConverter.GetPoint(in point2Wall),
            SectorTo = wall.NextSector,
            UpperTexture = BuildMapConverter.GetTextureInfo(in wall, in wall, false, new AssetStore()),
            MiddleTexture = BuildMapConverter.GetTextureInfo(in wall, in wall, true, new AssetStore()),
            LowerTexture = BuildMapConverter.GetTextureInfo(in wall, in nextWall, false, new AssetStore()),
            UpperShade = wall.Shade,
            LowerShade = nextWall.Shade
        };
    }

    internal FloorCeilSlope CalculateFloorCeilingSlope(MapSector sector, in SectorState state, MapWall parentWall, int wallFromXOffset, bool flipped)
    {
        (float floorZ_a, float ceilingZ_a) = CalculateZAtRotatedPoint(sector, in state, flipped ? _walls.For(parentWall).C2 : _walls.For(parentWall).C1, _walls);
        (float floorZ_b, float ceilingZ_b) = CalculateZAtRotatedPoint(sector, in state, flipped ? _walls.For(parentWall).C1 : _walls.For(parentWall).C2, _walls);

        float wallLengthX = _walls.For(parentWall).XRight - _walls.For(parentWall).XLeft;

        float floorSlopeIncr = (floorZ_b - floorZ_a) / wallLengthX;
        float ceilingSlopeIncr = (ceilingZ_b - ceilingZ_a) / wallLengthX;

        if (wallFromXOffset != 0f)
        {
            if (!flipped)
            {
                floorZ_a -= wallFromXOffset * floorSlopeIncr;
                ceilingZ_a -= wallFromXOffset * ceilingSlopeIncr;
            }
            else
            {
                floorZ_a += wallFromXOffset * floorSlopeIncr;
                ceilingZ_a += wallFromXOffset * ceilingSlopeIncr;
            }
        }

        return new FloorCeilSlope
        {
            CeilZ = ceilingZ_a,
            FloorZ = floorZ_a,
            CeilZIncrement = ceilingSlopeIncr,
            FloorZIncrement = floorSlopeIncr
        };
    }
}