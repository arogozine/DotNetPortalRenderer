using Tooling;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
// per-wall projection, texture and clamp calculations. The renderer owns one instance and passes in its pool and render context.
internal unsafe sealed class WallPass
{
    private readonly int _pixelWidth;
    private readonly AlignedMemoryPool _memoryPool;
    private readonly RenderContext _context;

    public WallPass(int pixelWidth, AlignedMemoryPool memoryPool, RenderContext context)
    {
        _pixelWidth = pixelWidth;
        _memoryPool = memoryPool;
        _context = context;
    }

    internal void CalculateUpperTextureYIncrement(RenderablePortalWall portalWall, GameTextureInfo textureInfo,
        MemoryPoolBucket topBucket = MemoryPoolBucket.WallStartClamped)
    {
        RenderableWall wall = portalWall.Wall;
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

        float textureStart = textureInfo.YOffset << 16;

        int* textureYIncrement = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.TextureYIncrement);
        int* startingYTexturePosition = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.StartingYTexturePosition);
        int* ceil = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* wallStartSloped = _memoryPool.GetBucketPtr<int>(topBucket);

        (int textureHeight, float scaledTextureHeight) = CalculateScale(wall.Sector, textureInfo);
        int textureHeightShifted = textureHeight << 16;

        int offset = portalWall.Offset;
        int wallFromX = portalWall.XLeft;
        int wallToX = portalWall.XRight;

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in wallFrame, offset);
        float wallStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float wallEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

        int length = wallToX - wallFromX;

        if (Vector.IsHardwareAccelerated && length > Vector<float>.Count)
        {
            int scalar = Vector<float>.Count - wallFromX & (Vector<float>.Count - 1);

            Scalar(wallFromX, wallFromX + scalar - 1);
            wallFromX += scalar;

            length = wallToX - wallFromX;
            int rem = length & (Vector<float>.Count - 1);
            wallToX -= rem;

            Vector<float> ceilDistIncrV = Vector.Create(ceilDistIncr * Vector<float>.Count);
            Vector<float> floorDistIncrV = Vector.Create(floorDistIncr * Vector<float>.Count);
            Vector<float> wallStartYv = Vector.CreateSequence(wallStartY, ceilDistIncr);
            Vector<float> wallEndYv = Vector.CreateSequence(wallEndY, floorDistIncr);

            Vector<float> scaledTextureHeightV = Vector.Create(scaledTextureHeight);
            Vector<float> textureStartV = Vector.Create(textureStart);

            for (int x = wallFromX; x < wallToX; x += Vector<float>.Count)
            {
                Vector<int> ceilingYv = Vector.LoadAligned(ceil + x);
                Vector<int> wallSlopedStartYv = Vector.LoadAligned(wallStartSloped + x);

                // ceiling (render start) is lower than sloped wall start
                // increment texture start to accomodate
                Vector<int> ceilDiffV = ceilingYv - wallSlopedStartYv;
                Vector<float> topOffsetV = Vector.Max(Vector.ConvertToSingle(ceilDiffV), Vector<float>.Zero);

                // slope hides part of the wall,
                // increment texture start to accomodate
                topOffsetV += Vector.ConvertToSingle(wallSlopedStartYv) - wallStartYv;

                Vector<float> textureYIncrV = scaledTextureHeightV / (wallEndYv - wallStartYv);
                Vector<float> textureYPosYv = Vector.FusedMultiplyAdd(topOffsetV, textureYIncrV, textureStartV);
                Vector<int> textureYPosYIntV = Vector.ConvertToInt32Native(textureYPosYv);

                for (int i = 0; i < Vector<float>.Count; i++)
                {
                    startingYTexturePosition[x + i] = SharedHelpers.EnsureOffsetIsPositive(textureHeightShifted, textureYPosYIntV[i]);
                }

                Vector.StoreAligned(Vector.ConvertToInt32Native(textureYIncrV), textureYIncrement + x);

                wallStartYv += ceilDistIncrV;
                wallEndYv += floorDistIncrV;
            }

            wallStartY = wallStartYv[0];
            wallEndY = wallEndYv[0];

            wallFromX = wallToX;
            wallToX += rem;

            Scalar(wallFromX, wallToX);
        }
        else
        {
            Scalar(wallFromX, wallToX);
        }

        return;

        void Scalar(int from, int to)
        {
            for (int x = from; x <= to; x++)
            {
                float textureYIncr = scaledTextureHeight / (wallEndY - wallStartY);

                int ceilingY = ceil[x];
                int wallSlopedStartY = wallStartSloped[x];

                Debug.Assert(ceilingY >= 0);

                float topOffset = 0f;

                // ceiling (render start) is lower than sloped wall start
                // increment texture start to accomodate
                if (ceilingY > wallSlopedStartY)
                {
                    topOffset += ceilingY - wallSlopedStartY;
                }

                // slope hides part of the wall,
                // increment texture start to accomodate
                topOffset += wallSlopedStartY - wallStartY;

                int textureYPosY = float.ConvertToIntegerNative<int>(textureStart + topOffset * textureYIncr);
                textureYPosY = SharedHelpers.EnsureOffsetIsPositive(textureHeightShifted, textureYPosY);

                startingYTexturePosition[x] = textureYPosY;
                textureYIncrement[x] = float.ConvertToIntegerNative<int>(textureYIncr);

                wallStartY += ceilDistIncr;
                wallEndY += floorDistIncr;
            }
        }
    }

    internal void CalculateLowerTextureYIncrement(RenderablePortalWall portalWall, GameTextureInfo textureInfo, ReadOnlySpan<RenderableSector> sectors)
    {
        if (textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.FromLower))
        {
            CalculateLowerTextureYIncrementForSwappedWalls(portalWall, textureInfo, sectors);
            return;
        }

        RenderableWall wall = portalWall.Wall;
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

        int textureStart = textureInfo.YOffset << 16;

        int* portalTo = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalTo);
        int* portalToClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalToClamped);
        int* startingYTexturePosition = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.StartingYTexturePosition);
        int* ceil = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* textureYIncrement = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.TextureYIncrement);

        (int textureHeight, float scaledTextureHeight) = CalculateScale(wall.Sector, textureInfo);
        int textureHeightShifted = textureHeight << 16;

        int offset = portalWall.Offset;
        int wallFromX = portalWall.XLeft;
        int wallToX = portalWall.XRight;

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in wallFrame, offset);
        float wallStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float wallEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

        CalculateLowerTextureYIncrementCore(
            portalTo, portalToClamped, ceil, startingYTexturePosition, textureYIncrement,
            wallFromX, wallToX, textureStart, textureHeightShifted, scaledTextureHeight,
            wallStartY, ceilDistIncr, wallEndY, floorDistIncr);
    }

    private void CalculateLowerTextureYIncrementForSwappedWalls(RenderablePortalWall portalWall, GameTextureInfo textureInfo, ReadOnlySpan<RenderableSector> sectors)
    {
        RenderableWall wall = portalWall.Wall;
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

        int textureStart = textureInfo.YOffset << 16;

        int* portalTo = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalTo);
        int* portalToClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalToClamped);
        int* startingYTexturePosition = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.StartingYTexturePosition);
        int* ceil = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* textureYIncrement = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.TextureYIncrement);

        RenderableSector neighborSector = sectors[wall.Neighbor!.Value];
        (float floorZ_a, float _) = SlopeMath.CalculateZAtPoint(neighborSector, portalWall.Wall.PointA);
        (float floorZ_b, float _) = SlopeMath.CalculateZAtPoint(neighborSector, portalWall.Wall.PointB);


        int neighborFloor = (int)MathF.Max(floorZ_a, floorZ_b);

        Debug.Assert(wall.Neighbor.HasValue);
        RenderableSector sector = wall.Sector;
        int lowerSectorHeight = neighborFloor - sector.Floor;
        int sectorHeight = sector.Ceiling - sector.Floor;
        int wallFromXOffset = portalWall.Offset;
        int wallFromX = portalWall.XLeft;
        int wallToX = portalWall.XRight;

        (int textureHeight, float scaledTextureHeight) = CalculateScale();
        int textureHeightShifted = textureHeight << 16;

        float scale = lowerSectorHeight / (float)sectorHeight;
        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in wallFrame, wallFromXOffset, scale);
        float wallStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float wallEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

        CalculateLowerTextureYIncrementCore(
            portalTo, portalToClamped, ceil, startingYTexturePosition, textureYIncrement,
            wallFromX, wallToX, textureStart, textureHeightShifted, scaledTextureHeight,
            wallStartY, ceilDistIncr, wallEndY, floorDistIncr);

        return;

        (int Height, float ScaledTextureHeight) CalculateScale()
        {
            int textureHeight = textureInfo.Height;

            float scaledTextureHeight;

            if (textureInfo.YScale is { } yScale)
            {
                yScale = lowerSectorHeight * yScale;
                scaledTextureHeight = (textureHeight << 16) * yScale;
            }
            else
            {
                scaledTextureHeight = lowerSectorHeight << 16;
            }

            return (textureHeight, scaledTextureHeight);
        }
    }

    private static void CalculateLowerTextureYIncrementCore(
        int* portalTo,
        int* portalToClamped,
        int* ceil,
        int* startingYTexturePosition,
        int* textureYIncrement,
        int wallFromX,
        int wallToX,
        int textureStart,
        int textureHeightShifted,
        float scaledTextureHeight,
        float wallStartY,
        float ceilDistIncr,
        float wallEndY,
        float floorDistIncr)
    {
        int length = wallToX - wallFromX;

        if (Vector.IsHardwareAccelerated && length > Vector<float>.Count)
        {
            int scalar = Vector<float>.Count - wallFromX & (Vector<float>.Count - 1);

            Scalar(wallFromX, wallFromX + scalar - 1);

            wallFromX += scalar;

            length = wallToX - wallFromX;
            int rem = length & (Vector<float>.Count - 1);
            wallToX -= rem;

            Vector<float> scaledTextureHeightV = Vector.Create(scaledTextureHeight);
            Vector<float> textureStartV = Vector.Create((float)textureStart);

            Vector<float> ceilDistIncrV = Vector.Create(ceilDistIncr * Vector<float>.Count);
            Vector<float> floorDistIncrV = Vector.Create(floorDistIncr * Vector<float>.Count);
            Vector<float> wallStartYv = Vector.CreateSequence(wallStartY, ceilDistIncr);
            Vector<float> wallEndYv = Vector.CreateSequence(wallEndY, floorDistIncr);

            for (int x = wallFromX; x < wallToX; x += Vector<float>.Count)
            {
                Vector<int> portalToYv = Vector.LoadAligned(portalTo + x);
                Vector<int> portalToSlopedYv = Vector.LoadAligned(portalToClamped + x);
                Vector<int> ceilYv = Vector.LoadAligned(ceil + x);

                Vector<int> ceilDiffV = ceilYv - portalToSlopedYv;
                Vector<float> topOffsetV = Vector.Max(Vector.ConvertToSingle(ceilDiffV), Vector<float>.Zero);

                topOffsetV += Vector.ConvertToSingle(portalToSlopedYv - portalToYv);

                Vector<float> textureYIncrV = scaledTextureHeightV / (wallEndYv - wallStartYv);
                topOffsetV *= textureYIncrV;

                Vector<float> textureYPosYv = textureStartV + topOffsetV;
                Vector<int> textureYPosYIntV = Vector.ConvertToInt32Native(textureYPosYv);

                for (int i = 0; i < Vector<float>.Count; i++)
                {
                    startingYTexturePosition[x + i] = SharedHelpers.EnsureOffsetIsPositive(textureHeightShifted, textureYPosYIntV[i]);
                }

                Vector.StoreAligned(Vector.ConvertToInt32Native(textureYIncrV), textureYIncrement + x);

                wallStartYv += ceilDistIncrV;
                wallEndYv += floorDistIncrV;
            }

            wallStartY = wallStartYv[0];
            wallEndY = wallEndYv[0];

            wallFromX = wallToX;
            wallToX += rem;

            Scalar(wallFromX, wallToX);
        }
        else
        {
            Scalar(wallFromX, wallToX);
        }

        return;

        void Scalar(int from, int to)
        {

            for (int x = from; x <= to; x++)
            {
                float textureYIncr = scaledTextureHeight / (wallEndY - wallStartY);

                int portalToY = portalTo[x];
                int portalToSlopedY = portalToClamped[x];
                int ceilY = ceil[x];

                float topOffset = 0;

                if (portalToSlopedY < ceilY)
                {
                    topOffset -= portalToSlopedY - ceilY;
                }

                topOffset += portalToSlopedY - portalToY;
                topOffset *= textureYIncr;

                int textureYPosY = float.ConvertToIntegerNative<int>(textureStart + topOffset);
                textureYPosY = SharedHelpers.EnsureOffsetIsPositive(textureHeightShifted, textureYPosY);

                Debug.Assert(textureYPosY < textureHeightShifted);

                startingYTexturePosition[x] = textureYPosY;
                textureYIncrement[x] = float.ConvertToIntegerNative<int>(textureYIncr);

                wallStartY += ceilDistIncr;
                wallEndY += floorDistIncr;
            }
        }
    }

    internal void CalculateDistance(RenderablePortalWall renderableWall)
    {
        float* distance = _memoryPool.GetBucketPtr<float>(MemoryPoolBucket.Distance);

        RenderableWall wall = renderableWall.Wall;
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        (float cameraRay, float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(wallFrame.R1, wallFrame.R2, _pixelWidth, wallFromX);

        int length = wallToX - wallFromX;

        if (Vector.IsHardwareAccelerated && length > Vector<float>.Count)
        {
            float* cameraRaySpan = stackalloc float[Vector<float>.Count];

            int scalar = Vector<float>.Count - wallFromX & (Vector<float>.Count - 1);

            Scalar(wallFromX, wallFromX + scalar - 1);
            wallFromX += scalar;

            length = wallToX - wallFromX;
            int rem = length & (Vector<float>.Count - 1);
            wallToX -= rem;

            Vector<float> t1V = Vector.Create(t1);
            Vector<float> d2yV = Vector.Create(d2y);
            Vector<float> negD2xV = Vector.Create(-d2x);

            for (int x = wallFromX; x < wallToX; x += Vector<float>.Count)
            {
                // precision seems critical here
                // so we fall back to scalar math here
                // Vector.CreateSequence and cameraRayV + strideV produce
                // a slightly different result
                for (int i = 0; i < Vector<float>.Count; i++)
                {
                    cameraRaySpan[i] = cameraRay;
                    cameraRay += cameraWidthIncr;
                }

                Vector<float> cameraRayV = Vector.Load(cameraRaySpan);
                Vector<float> denominatorV = Vector.FusedMultiplyAdd(cameraRayV, d2yV, negD2xV);
                Vector<float> resultV = t1V / denominatorV;
                Vector.StoreAligned(resultV, distance + x);
            }

            wallFromX = wallToX;
            wallToX += rem;

            Scalar(wallFromX, wallToX);
        }
        else
        {
            Scalar(wallFromX, wallToX);
        }

        return;

        void Scalar(int from, int to)
        {
            for (int x = from; x <= to; x++, cameraRay += cameraWidthIncr)
            {
                distance[x] = WallProjection.CalculateDistance2(cameraRay, t1, d2y, d2x);
            }
        }
    }

    internal void CalculateTextureDistanceAndXPosition(RenderablePortalWall renderableWall, GameTextureInfo textureInfo)
    {
        float* cameraRaySpan = stackalloc float[Vector<float>.Count];
        int* xLocation = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.TextureXLocation);
        float* distance = _memoryPool.GetBucketPtr<float>(MemoryPoolBucket.Distance);

        int width = _pixelWidth;

        RenderableWall wall = renderableWall.Wall;
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;


        int textureHeight = textureInfo.Height;
        int textureWidth = textureInfo.Width;
        float xOffset = SharedHelpers.EnsureOffsetIsPositive(textureInfo.Width, textureInfo.XOffset);

        if (textureInfo.XScale is { } xScale)
        {
            float wallLength = wallFrame.Length;
            xScale = xScale / wallLength * textureWidth;
        }
        else
        {
            xScale = 1f;
        }

        (float cameraRay, float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(wallFrame.R1, wallFrame.R2, width, wallFromX);

        bool flipX = textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.MirrorX);

        float rX = flipX ? wallFrame.R2.X : wallFrame.R1.X;
        float rY = flipX ? wallFrame.R2.Y : wallFrame.R1.Y;

        if (SharedHelpers.IsPowerOfTwo(textureWidth))
        {
            PowerOfTwo();
        }
        else
        {
            OddTextureWidth();
        }

        return;

        void PowerOfTwo()
        {
            int textureWidthMask = textureWidth - 1;
            int length = wallToX - wallFromX;

            if (Vector.IsHardwareAccelerated && length > Vector<float>.Count)
            {
                int vCount = Vector<float>.Count;
                int rem = length & (vCount - 1);
                wallToX -= rem;

                Vector<float> t1V = Vector.Create(t1);
                Vector<float> d2yV = Vector.Create(d2y);
                Vector<float> d2xV = Vector.Create(d2x);
                Vector<float> rXV = Vector.Create(rX);
                Vector<float> rYV = Vector.Create(rY);
                Vector<float> xScaleV = Vector.Create(xScale);
                Vector<float> xOffsetV = Vector.Create(xOffset);
                Vector<int> textureWidthMaskV = Vector.Create(textureWidthMask);
                Vector<int> textureHeightV = Vector.Create(textureHeight);

                for (int x = wallFromX; x < wallToX; x += vCount)
                {
                    // precision seems critical here
                    // so we fall back to scalar math here
                    // Vector.CreateSequence and cameraRayV + strideV produce
                    // a slightly different result
                    for (int i = 0; i < Vector<float>.Count; i++)
                    {
                        cameraRaySpan[i] = cameraRay;
                        cameraRay += cameraWidthIncr;
                    }
                    Vector<float> cameraRayV = Vector.Load(cameraRaySpan);

                    (Vector<float> fromToXdistV, Vector<float> fromToYdistV) = WallProjection.CalculateRayIntersection(cameraRayV, t1V, d2yV, d2xV);

                    Vector<float> distXV = rXV - fromToXdistV;
                    Vector<float> distYV = rYV - fromToYdistV;

                    Vector<float> textureDistV = Vector.SquareRoot(distXV * distXV + distYV * distYV);
                    Vector<int> textureDistIntV = Vector.ConvertToInt32Native(Vector.FusedMultiplyAdd(textureDistV, xScaleV, xOffsetV));
                    Vector<int> xLocationV = (textureDistIntV & textureWidthMaskV) * textureHeightV;

                    Vector.Store(xLocationV, xLocation + x);
                    Vector.Store(fromToYdistV, distance + x);
                }

                wallFromX = wallToX;
                wallToX += rem;
            }

            for (int x = wallFromX; x <= wallToX; x++, cameraRay += cameraWidthIncr)
            {
                (float fromToXdist, float fromToYdist) = WallProjection.CalculateRayIntersection(cameraRay, t1, d2y, d2x);

                float distX = rX - fromToXdist;
                float distY = rY - fromToYdist;

                float textureDist = MathF.Sqrt(distX * distX + distY * distY);
                int textureDistInt = float.ConvertToIntegerNative<int>(MathF.FusedMultiplyAdd(textureDist, xScale, xOffset));
                xLocation[x] = (textureDistInt & textureWidthMask) * textureHeight;

                Debug.Assert(xLocation[x] >= 0);

                distance[x] = fromToYdist;
            }
        }

        void OddTextureWidth()
        {
            int length = wallToX - wallFromX;

            if (Vector.IsHardwareAccelerated && length > Vector<float>.Count)
            {
                int vCount = Vector<float>.Count;
                int rem = length & (vCount - 1);
                wallToX -= rem;

                Vector<float> t1V = Vector.Create(t1);
                Vector<float> d2yV = Vector.Create(d2y);
                Vector<float> d2xV = Vector.Create(d2x);
                Vector<float> rXV = Vector.Create(rX);
                Vector<float> rYV = Vector.Create(rY);
                Vector<float> xScaleV = Vector.Create(xScale);
                Vector<float> xOffsetV = Vector.Create(xOffset);

                for (int x = wallFromX; x < wallToX; x += vCount)
                {
                    // precision seems critical here
                    // so we fall back to scalar math here
                    // Vector.CreateSequence and cameraRayV + strideV produce
                    // a slightly different result
                    for (int i = 0; i < Vector<float>.Count; i++)
                    {
                        cameraRaySpan[i] = cameraRay;
                        cameraRay += cameraWidthIncr;
                    }
                    Vector<float> cameraRayV = Vector.Load(cameraRaySpan);

                    (Vector<float> fromToXdistV, Vector<float> fromToYdistV) = WallProjection.CalculateRayIntersection(cameraRayV, t1V, d2yV, d2xV);

                    Vector<float> distXV = rXV - fromToXdistV;
                    Vector<float> distYV = rYV - fromToYdistV;

                    Vector<float> textureDistV = Vector.SquareRoot(distXV * distXV + distYV * distYV);
                    Vector<int> textureDistIntV = Vector.ConvertToInt32Native(Vector.FusedMultiplyAdd(textureDistV, xScaleV, xOffsetV));

                    for (int i = 0; i < Vector<float>.Count; i++)
                    {
                        xLocation[x + i] = (textureDistIntV[i] % textureWidth) * textureHeight;
                    }

                    Vector.Store(fromToYdistV, distance + x);
                }

                wallFromX = wallToX;
                wallToX += rem;
            }

            for (int x = wallFromX; x <= wallToX; x++, cameraRay += cameraWidthIncr)
            {
                (float fromToXdist, float fromToYdist) = WallProjection.CalculateRayIntersection(cameraRay, t1, d2y, d2x);

                float distX = rX - fromToXdist;
                float distY = rY - fromToYdist;

                float textureDist = MathF.Sqrt(distX * distX + distY * distY);
                int textureDistInt = float.ConvertToIntegerNative<int>(MathF.FusedMultiplyAdd(textureDist, xScale, xOffset));
                xLocation[x] = (textureDistInt % textureWidth) * textureHeight;

                Debug.Assert(xLocation[x] >= 0);

                distance[x] = fromToYdist;
            }
        }
    }

    internal void CalculateTextureXPositionFromDistance(RenderablePortalWall renderableWall, GameTextureInfo textureInfo)
    {
        float* cameraRaySpan = stackalloc float[Vector<float>.Count];
        int* xLocation = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.TextureXLocation);
        float* distance = _memoryPool.GetBucketPtr<float>(MemoryPoolBucket.Distance);

        int width = _pixelWidth;

        RenderableWall wall = renderableWall.Wall;
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;


        int textureHeight = textureInfo.Height;
        int textureWidth = textureInfo.Width;
        float xOffset = SharedHelpers.EnsureOffsetIsPositive(textureInfo.Width, textureInfo.XOffset);

        if (textureInfo.XScale is { } xScale)
        {
            float wallLength = wallFrame.Length;
            xScale = xScale / wallLength * textureWidth;
        }
        else
        {
            xScale = 1f;
        }

        (float cameraRay, float cameraWidthIncr, _, _, _) = WallProjection.CalculateCameraRay(wallFrame.R1, wallFrame.R2, width, wallFromX);

        bool flipX = textureInfo.RenderingOptions.HasFlag(TextureRenderingOptions.MirrorX);

        float rX = flipX ? wallFrame.R2.X : wallFrame.R1.X;
        float rY = flipX ? wallFrame.R2.Y : wallFrame.R1.Y;

        if (SharedHelpers.IsPowerOfTwo(textureWidth))
        {
            PowerOfTwo();
        }
        else
        {
            OddTextureWidth();
        }

        return;

        void PowerOfTwo()
        {
            int textureWidthMask = textureWidth - 1;
            int length = wallToX - wallFromX;

            if (Vector.IsHardwareAccelerated && length > Vector<float>.Count)
            {
                int vCount = Vector<float>.Count;
                int rem = length & (vCount - 1);
                wallToX -= rem;

                Vector<float> rXV = Vector.Create(rX);
                Vector<float> rYV = Vector.Create(rY);
                Vector<float> xScaleV = Vector.Create(xScale);
                Vector<float> xOffsetV = Vector.Create(xOffset);
                Vector<int> textureWidthMaskV = Vector.Create(textureWidthMask);
                Vector<int> textureHeightV = Vector.Create(textureHeight);

                for (int x = wallFromX; x < wallToX; x += vCount)
                {
                    // precision seems critical here
                    // so we fall back to scalar math here
                    // Vector.CreateSequence and cameraRayV + strideV produce
                    // a slightly different result
                    for (int i = 0; i < Vector<float>.Count; i++)
                    {
                        cameraRaySpan[i] = cameraRay;
                        cameraRay += cameraWidthIncr;
                    }
                    Vector<float> cameraRayV = Vector.Load(cameraRaySpan);

                    Vector<float> fromToYdistV = Vector.Load(distance + x);
                    Vector<float> fromToXdistV = fromToYdistV * cameraRayV;

                    Vector<float> distXV = rXV - fromToXdistV;
                    Vector<float> distYV = rYV - fromToYdistV;

                    Vector<float> textureDistV = Vector.SquareRoot(distXV * distXV + distYV * distYV);
                    Vector<int> textureDistIntV = Vector.ConvertToInt32Native(Vector.FusedMultiplyAdd(textureDistV, xScaleV, xOffsetV));
                    Vector<int> xLocationV = (textureDistIntV & textureWidthMaskV) * textureHeightV;

                    Vector.Store(xLocationV, xLocation + x);
                }

                wallFromX = wallToX;
                wallToX += rem;
            }

            for (int x = wallFromX; x <= wallToX; x++, cameraRay += cameraWidthIncr)
            {
                float fromToYdist = distance[x];
                float fromToXdist = fromToYdist * cameraRay;

                float distX = rX - fromToXdist;
                float distY = rY - fromToYdist;

                float textureDist = MathF.Sqrt(distX * distX + distY * distY);
                int textureDistInt = float.ConvertToIntegerNative<int>(MathF.FusedMultiplyAdd(textureDist, xScale, xOffset));
                xLocation[x] = (textureDistInt & textureWidthMask) * textureHeight;

                Debug.Assert(xLocation[x] >= 0);
            }
        }

        void OddTextureWidth()
        {
            int length = wallToX - wallFromX;

            if (Vector.IsHardwareAccelerated && length > Vector<float>.Count)
            {
                int vCount = Vector<float>.Count;
                int rem = length & (vCount - 1);
                wallToX -= rem;

                Vector<float> rXV = Vector.Create(rX);
                Vector<float> rYV = Vector.Create(rY);
                Vector<float> xScaleV = Vector.Create(xScale);
                Vector<float> xOffsetV = Vector.Create(xOffset);

                for (int x = wallFromX; x < wallToX; x += vCount)
                {
                    // precision seems critical here
                    // so we fall back to scalar math here
                    // Vector.CreateSequence and cameraRayV + strideV produce
                    // a slightly different result
                    for (int i = 0; i < Vector<float>.Count; i++)
                    {
                        cameraRaySpan[i] = cameraRay;
                        cameraRay += cameraWidthIncr;
                    }
                    Vector<float> cameraRayV = Vector.Load(cameraRaySpan);

                    Vector<float> fromToYdistV = Vector.Load(distance + x);
                    Vector<float> fromToXdistV = fromToYdistV * cameraRayV;

                    Vector<float> distXV = rXV - fromToXdistV;
                    Vector<float> distYV = rYV - fromToYdistV;

                    Vector<float> textureDistV = Vector.SquareRoot(distXV * distXV + distYV * distYV);
                    Vector<int> textureDistIntV = Vector.ConvertToInt32Native(Vector.FusedMultiplyAdd(textureDistV, xScaleV, xOffsetV));

                    for (int i = 0; i < Vector<float>.Count; i++)
                    {
                        xLocation[x + i] = (textureDistIntV[i] % textureWidth) * textureHeight;
                    }
                }

                wallFromX = wallToX;
                wallToX += rem;
            }

            for (int x = wallFromX; x <= wallToX; x++, cameraRay += cameraWidthIncr)
            {
                float fromToYdist = distance[x];
                float fromToXdist = fromToYdist * cameraRay;

                float distX = rX - fromToXdist;
                float distY = rY - fromToYdist;

                float textureDist = MathF.Sqrt(distX * distX + distY * distY);
                int textureDistInt = float.ConvertToIntegerNative<int>(MathF.FusedMultiplyAdd(textureDist, xScale, xOffset));
                xLocation[x] = (textureDistInt % textureWidth) * textureHeight;

                Debug.Assert(xLocation[x] >= 0);
            }
        }
    }


    internal void CalculatePortalClamp(RenderablePortalWall renderableWall)
    {
        RenderColumnStatus* status = _memoryPool.GetBucketPtr<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);

        int* wallStartClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
        int* wallEndClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);

        int* portalFromClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalFromClamped);
        int* portalToClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalToClamped);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        int length = wallToX - wallFromX;

        if (Vector.IsHardwareAccelerated && length > Vector<int>.Count)
        {
            int scalar = Vector<int>.Count - wallFromX & (Vector<int>.Count - 1);

            Scalar(wallFromX, wallFromX + scalar - 1);
            wallFromX += scalar;

            length = wallToX - wallFromX;
            int rem = length & (Vector<int>.Count - 1);
            wallToX -= rem;

            Vector<int> finishedFlag = Vector.Create((int)RenderColumnStatus.FinishedRendering);

            for (int x = wallFromX; x < wallToX; x += Vector<int>.Count)
            {
                Vector<int> statusV = Vector.LoadAligned((int*)(status + x));
                Vector<int> wallStartV = Vector.LoadAligned(wallStartClamped + x);
                Vector<int> wallEndV = Vector.LoadAligned(wallEndClamped + x);
                Vector<int> portalFromV = Vector.LoadAligned(portalFromClamped + x);
                Vector<int> portalToV = Vector.LoadAligned(portalToClamped + x);

                Vector<int> clampedFrom = Vector.ClampNative(portalFromV, wallStartV, wallEndV);
                Vector<int> clampedTo = Vector.ClampNative(portalToV, wallStartV, wallEndV);

                // keep original values for finished columns, use clamped elsewhere
                Vector<int> isFinished = Vector.Equals(statusV & finishedFlag, finishedFlag);

                Vector.StoreAligned(Vector.ConditionalSelect(isFinished, portalFromV, clampedFrom), portalFromClamped + x);
                Vector.StoreAligned(Vector.ConditionalSelect(isFinished, portalToV, clampedTo), portalToClamped + x);
            }

            wallFromX = wallToX;
            wallToX += rem;

            Scalar(wallFromX, wallToX);
        }
        else
        {
            Scalar(wallFromX, wallToX);
        }

        return;

        void Scalar(int from, int to)
        {
            for (int x = from; x <= to; x++)
            {
                if (status[x].IsFinished)
                {
                    continue;
                }

                int wallStartClampedY = wallStartClamped[x];
                int wallEndClampedY = wallEndClamped[x];

                int portalFromClampedY = portalFromClamped[x];
                int portalToClampedY = portalToClamped[x];

                portalFromClampedY = Math.Clamp(portalFromClampedY, wallStartClampedY, wallEndClampedY);
                portalToClampedY = Math.Clamp(portalToClampedY, wallStartClampedY, wallEndClampedY);

                portalFromClamped[x] = portalFromClampedY;
                portalToClamped[x] = portalToClampedY;
            }
        }
    }

    internal void CalculateWallClamp(RenderablePortalWall renderableWall)
    {
        RenderColumnStatus* statusPtr = _memoryPool.GetBucketPtr<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);

        int* wallStartClampedPtr = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
        int* wallEndClampedPtr = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);
        int* ceilingStartPtr = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEndPtr = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;
        int length = wallToX - wallFromX;

        if (Vector.IsHardwareAccelerated && length > Vector<int>.Count)
        {
            Vector<int> wallMask = Vector.Create((int)(RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall));

            int scalar = Vector<float>.Count - wallFromX & (Vector<float>.Count - 1);

            Scalar(wallFromX, wallFromX + scalar - 1);
            wallFromX += scalar;

            length = wallToX - wallFromX;
            int rem = length & (Vector<float>.Count - 1);
            wallToX -= rem;


            for (int x = wallFromX; x < wallToX; x += Vector<int>.Count)
            {
                Vector<int> statusV = Vector.LoadAligned((int*)(statusPtr + x));

                Vector<int> ceilingStartY = Vector.LoadAligned(ceilingStartPtr + x);
                Vector<int> floorEndY = Vector.LoadAligned(floorEndPtr + x);

                Vector<int> wallStartY = Vector.LoadAligned(wallStartClampedPtr + x);
                Vector<int> wallEndY = Vector.LoadAligned(wallEndClampedPtr + x);

                Vector<int> clamptedFromY = Vector.ClampNative(wallStartY, ceilingStartY, floorEndY);
                Vector<int> clamptedToY = Vector.ClampNative(wallEndY, ceilingStartY, floorEndY);

                Vector.StoreAligned(clamptedFromY, wallStartClampedPtr + x);
                Vector.StoreAligned(clamptedToY, wallEndClampedPtr + x);

                // no need for conditional select to preserve already-finished lanes:
                // WallStartClamped/WallEndClamped are only ever read for columns that are
                // still Calculated (FinishedRendering never coexists with Calculated), so
                // overwriting them here for already-finished lanes is harmless
                statusV &= wallMask;
                Vector<int> notRenderable = ~Vector.Equals(statusV, wallMask);
                statusV = notRenderable | Vector.GreaterThanOrEqual(clamptedFromY, clamptedToY);

                for (int i = 0; i < Vector<int>.Count; i++)
                {
                    if (statusV[i] != 0)
                    {
                        statusPtr[x + i] = RenderColumnStatus.FinishedRendering;
                    }
                }
            }

            wallFromX = wallToX;
            wallToX += rem;

            Scalar(wallFromX, wallToX);
        }
        else
        {
            Scalar(wallFromX, wallToX);
        }


        return;

        void Scalar(int from, int to)
        {
            for (int x = from; x <= to; x++)
            {
                if (statusPtr[x].IsFinished)
                {
                    continue;
                }

                int ceilingStartY = ceilingStartPtr[x];
                int floorEndY = floorEndPtr[x];

                int wallStartY = wallStartClampedPtr[x];
                int wallEndY = wallEndClampedPtr[x];

                int clamptedFromY = Math.Clamp(wallStartY, ceilingStartY, floorEndY);
                int clamptedToY = Math.Clamp(wallEndY, ceilingStartY, floorEndY);

                Debug.Assert(ceilingStartY >= 0);
                Debug.Assert(floorEndY >= 0);
                wallStartClampedPtr[x] = clamptedFromY;
                wallEndClampedPtr[x] = clamptedToY;

                if (!statusPtr[x].WallRenderable || clamptedFromY >= clamptedToY)
                {
                    statusPtr[x] = RenderColumnStatus.FinishedRendering;
                }
            }
        }
    }

    internal void CalculateNewFloorCeiling(int from, int to)
    {
        int* portalFromClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalFromClamped);
        int* portalToClamped = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalToClamped);

        int* ceilingStart = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
        int* floorEnd = _memoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

        RenderColumnStatus* status = _memoryPool.GetBucketPtr<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);

        int length = to - from;

        if (Vector.IsHardwareAccelerated && length > Vector<int>.Count)
        {
            int scalar = Vector<int>.Count - from & (Vector<int>.Count - 1);

            Scalar(from, from + scalar - 1);
            from += scalar;

            length = to - from;
            int rem = length & (Vector<int>.Count - 1);
            to -= rem;

            Vector<int> wallRenderableMask = Vector.Create((int)(RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall));
            Vector<int> canRenderWallV = Vector.Create((int)RenderColumnStatus.CanRenderWall);
            Vector<int> finishedFlagV = Vector.Create((int)RenderColumnStatus.FinishedRendering);

            for (int x = from; x < to; x += Vector<int>.Count)
            {
                Vector<int> statusV = Vector.LoadAligned((int*)(status + x));
                Vector<int> portalFromV = Vector.LoadAligned(portalFromClamped + x);
                Vector<int> portalToV = Vector.LoadAligned(portalToClamped + x);

                Vector<int> isRenderable = Vector.Equals(Vector.BitwiseAnd(statusV, wallRenderableMask), wallRenderableMask);
                Vector<int> isNotRenderable = ~isRenderable;

                // no need for conditional select to match scalar option,
                Vector.StoreAligned(portalFromV, ceilingStart + x);
                Vector.StoreAligned(portalToV, floorEnd + x);

                Vector<int> newStatusV = Vector.ConditionalSelect(isNotRenderable, finishedFlagV, statusV ^ canRenderWallV);
                Vector.StoreAligned(newStatusV, (int*)(status + x));
            }

            from = to;
            to += rem;

            Scalar(from, to);
        }
        else
        {
            Scalar(from, to);
        }

        return;

        void Scalar(int scalarFrom, int scalarTo)
        {
            for (int x = scalarFrom; x <= scalarTo; x++)
            {
                if (!status[x].WallRenderable)
                {
                    status[x] = RenderColumnStatus.FinishedRendering;
                    continue;
                }

                ceilingStart[x] = portalFromClamped[x];
                floorEnd[x] = portalToClamped[x];
                status[x] ^= RenderColumnStatus.CanRenderWall;
            }
        }
    }

    public RenderColumnStatus NewDepth()
    {
        Span<RenderColumnStatus> status = _memoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
        ReadOnlySpan<int> ceilingStart = _memoryPool.GetBucket<int>(MemoryPoolBucket.CeilingStart);
        ReadOnlySpan<int> wallStart = _memoryPool.GetBucket<int>(MemoryPoolBucket.WallStartClamped);
        ReadOnlySpan<int> wallEnd = _memoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped);
        ReadOnlySpan<int> floorEnd = _memoryPool.GetBucket<int>(MemoryPoolBucket.FloorEnd);

        RenderColumnStatus renderColumnStatus = default;

        for (int i = 0; i < status.Length; i++)
        {
            RenderColumnStatus columnStatus = status[i];

            if (columnStatus.IsFinished)
            {
                continue;
            }
            else if (columnStatus.IsCalculated)
            {
                columnStatus = RecalculateRenderWindow(i, false, status, ceilingStart, floorEnd, wallStart, wallEnd);
            }
            else
            {
                columnStatus = RenderColumnStatus.FinishedRendering;
                status[i] = RenderColumnStatus.FinishedRendering;
            }

            renderColumnStatus |= columnStatus;
        }

        // this allows us to know what, if anything, we can still render
        return renderColumnStatus;
    }

    public static RenderColumnStatus RecalculateRenderWindow(
        int x,
        bool calculated,
        scoped Span<RenderColumnStatus> status,
        scoped ReadOnlySpan<int> ceilingStart,
        scoped ReadOnlySpan<int> floorEnd,
        scoped ReadOnlySpan<int> wallStart,
        scoped ReadOnlySpan<int> wallEnd
        )
    {
        RenderColumnStatus statusY;
        int ceilingStartY = ceilingStart[x];
        int floorEndY = floorEnd[x];
        int wallStartY = wallStart[x];
        int wallEndY = wallEnd[x];

        bool windowExists = ceilingStartY < floorEndY;

        bool canRenderCeiling = windowExists && ceilingStartY < wallStartY && ceilingStartY < floorEndY;
        bool canRenderFloor = windowExists && wallEndY < floorEndY;
        bool canRenderWall = windowExists && wallStartY < wallEndY && ceilingStartY < floorEndY;
        bool canRenderPortal = windowExists && floorEndY < ceilingStartY && wallStartY < floorEndY;

        Debug.Assert(!canRenderPortal);

        RenderColumnStatus startingStatus = calculated ? RenderColumnStatus.Calculated : default;

        if (!windowExists || !(canRenderCeiling || canRenderFloor || canRenderWall || canRenderPortal))
        {
            statusY = RenderColumnStatus.FinishedRendering;
        }
        else
        {
            statusY = startingStatus;

            if (canRenderCeiling)
            {
                statusY |= RenderColumnStatus.CanRenderCeiling;
            }

            if (canRenderFloor)
            {
                statusY |= RenderColumnStatus.CanRenderFloor;
            }

            if (canRenderWall)
            {
                statusY |= RenderColumnStatus.CanRenderWall;
            }

            if (canRenderPortal)
            {
                statusY |= RenderColumnStatus.CanRenderPortal;
            }
        }

        status[x] = statusY;
        return statusY;
    }

    internal Span<ushort> DetermineMaxHorizontalRenderingDistance(RenderablePortalWall renderableWall, uint* wallStartPtr, uint* wallEndPtr, bool usePrimaryTempBuckets)
    {
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        Span<ushort> repeatedCount = _memoryPool.GetBucket<ushort>(usePrimaryTempBuckets ? MemoryPoolBucket.Temp : MemoryPoolBucket.Temp3)[wallFromX..(wallToX + 1)];
        repeatedCount.Fill((ushort)repeatedCount.Length);

        // set repeat count to 0 where there is nothing to draw
        RenderColumnStatus* statusPtr = _memoryPool.GetBucketPtr<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus);
        statusPtr += wallFromX;

        for (int x = wallFromX; x <= wallToX; x++)
        {
            uint wallStart = wallStartPtr[x];
            uint wallEnd = wallEndPtr[x];

            if (!(*statusPtr).WallRenderable || wallStart >= wallEnd)
            {
                repeatedCount[x - wallFromX] = 0;
            }

            statusPtr++;
        }

        return repeatedCount;
    }

    #region Pre Calculate

    internal void PrecalculateBasicWallDistance(RenderablePortalWall renderableWall)
    {
        Debug.Assert(renderableWall.Wall.MiddleTexture != null);

        CalculateUpperTextureYIncrement(renderableWall, renderableWall.Wall.MiddleTexture);
        CalculateWallClamp(renderableWall);
        CalculateTextureDistanceAndXPosition(renderableWall, renderableWall.Wall.MiddleTexture!);
    }

    internal static (int Height, float ScaledTextureHeight) CalculateScale(
        RenderableSector sector,
        GameTextureInfo wallTexture)
    {
        int textureHeight = wallTexture.Height;

        float scaledTextureHeight;

        if (wallTexture.YScale is { } yScale)
        {
            yScale = (sector.Ceiling - sector.Floor) * yScale;
            scaledTextureHeight = (textureHeight << 16) * yScale;
        }
        else
        {
            scaledTextureHeight = (sector.Ceiling - sector.Floor) << 16;
        }

        return (textureHeight, scaledTextureHeight);
    }

    #endregion

    #region Calculation Helpers

    internal (bool RenderLower, bool RenderUpper, bool IsBasicWall) CalculateCanRenderPortalWall(ReadOnlySpan<RenderableSector> sectors, RenderableWall wall)
    {
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);
        Debug.Assert(wall.Neighbor != null);

        RenderableSector sector = wall.Sector;
        RenderableSector neighborSector = sectors[wall.Neighbor.Value];
        bool wallSloped = sector.Settings.Sloped || neighborSector.Settings.Sloped;

        bool renderLower, renderUpper, basicWall;
        float sectorHeight, ceilOffset, floorOffset;

        if (wallSloped)
        {
            (float floorZ_a, float ceilingZ_a) = ViewSlopeMath.CalculateZAtRotatedPoint(sector, wallFrame.R1, _context.WallFrames);
            (float floorZ_b, float ceilingZ_b) = ViewSlopeMath.CalculateZAtRotatedPoint(sector, wallFrame.R2, _context.WallFrames);

            (float p_floorZ_a, float p_ceilingZ_a) = SlopeMath.CalculateZAtPoint(neighborSector, wallFrame.R1, wallFrame.NeighborSlopeRef1, wallFrame.NeighborSlopeRef2);
            (float p_floorZ_b, float p_ceilingZ_b) = SlopeMath.CalculateZAtPoint(neighborSector, wallFrame.R2, wallFrame.NeighborSlopeRef1, wallFrame.NeighborSlopeRef2);

            (sectorHeight, ceilOffset, floorOffset) = SlopeMath.CalculatePortalOffsets(floorZ_a, ceilingZ_a, p_floorZ_a, p_ceilingZ_a);

            renderLower = floorOffset != 0;
            renderUpper = ceilOffset != 0;
            basicWall = !(floorOffset == sectorHeight || sectorHeight == -ceilOffset);

            (sectorHeight, ceilOffset, floorOffset) = SlopeMath.CalculatePortalOffsets(floorZ_b, ceilingZ_b, p_floorZ_b, p_ceilingZ_b);

            renderLower |= floorOffset != 0;
            renderUpper |= ceilOffset != 0;
            basicWall |= (floorOffset == sectorHeight || sectorHeight == -ceilOffset);

            return (renderLower, renderUpper, basicWall);
        }
        else
        {
            (sectorHeight, ceilOffset, floorOffset) = CalculatePortalOffsets(sectors, wall);

            renderLower = floorOffset != 0;
            renderUpper = ceilOffset != 0;
            basicWall = !(floorOffset == sectorHeight || sectorHeight == -ceilOffset);

            return (renderLower, renderUpper, basicWall);
        }
    }

    internal static (float SectorHeight, float CeilingOffset, float FloorOffset) CalculatePortalOffsets(
        scoped ReadOnlySpan<RenderableSector> sectors, RenderableWall wall)
    {
        Debug.Assert(wall.Neighbor != null);

        RenderableSector sector = wall.Sector;
        RenderableSector neighborSector = sectors[wall.Neighbor.Value];

        return SlopeMath.CalculatePortalOffsets(sector.Floor, sector.Ceiling, neighborSector.Floor, neighborSector.Ceiling);
    }

    #endregion
}
