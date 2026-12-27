using Tooling;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using System.Runtime.Intrinsics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering.Flats;

// AI Assisted
// floors and ceilings
internal sealed unsafe class FlatPass
{
    private readonly int _pixelWidth;
    private readonly void* _buffer;
    private readonly float* _rowDistances;
    private readonly WallFrameBuffer _wallFrames;
    private readonly TextureStore _textures;
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly GameRules _rules;

    public FlatPass(FrameResources resources, GameRules rules)
    {
        _pixelWidth = resources.PixelWidth;
        _buffer = resources.Buffer;
        _rowDistances = resources.RowDistances;
        _wallFrames = resources.WallFrames;
        _textures = resources.Textures;
        _rules = rules;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
    }

    // wall aligned slopes measure texels along the slope, perpendicular to the first wall
    private static float SlopeTextureStretch(bool rotated, bool sloped, float? slope)
    {
        return rotated && sloped ? MathF.Sqrt(float.FusedMultiplyAdd(slope!.Value, slope.Value, 1f)) : 1f;
    }

    [SkipLocalsInit]
    public void RenderCeilingVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        RenderColumnStatus* statusPtr = _window.StatusPtr;
        int* ceilingStart = _window.CeilingStartPtr;
        int* wallStartSloped = _rows.TopPtr;
        int* floorEnd = _window.FloorEndPtr;
        int* wallStartClampedPtr = scratch.RowsPtr;
        wallStartClampedPtr += sectorFromX;

        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        bool rotated = state.Settings.HasFlag(MapSectorSettings.RotateCeiling);

        int width = _pixelWidth;

        float pz = frame.Eye.Z;
        float yCeil = state.Ceiling - pz;

        GameTextureInfo ceilingTexture = state.CeilingTexture;

        int textureWidth = ceilingTexture.Width;
        int textureHeightMask = ceilingTexture.Height - 1;
        int textureWidthMask = ceilingTexture.Width - 1;

        (float xOffset, float yOffset, XyOpts xyOpts) = _rules.DetermineOffsets(ceilingTexture);

        Unsafe.SkipInit(out Vector<float> rSinV);
        Unsafe.SkipInit(out Vector<float> rCosV);
        Unsafe.SkipInit(out Vector<float> alignXV);
        Unsafe.SkipInit(out Vector<float> alignYV);

        if (rotated)
        {
            (float rSin, float rCos) = MathF.SinCos(state.CeilingRotation!.Value);
            rSinV = Vector.Create(rSin);
            rCosV = Vector.Create(rCos);

            (float aX, float aY) = sector.FlatAlignPoint ?? sector.Walls[0].PointA;  // mirrored copies align to the real sector's point

            alignXV = Vector.Create(aX);
            alignYV = Vector.Create(aY);
        }

        var transform = TextureTransform.Normal;

        if (xyOpts.HasFlag(XyOpts.FlipX))
        {
            transform |= TextureTransform.FlippedX;
            xyOpts ^= XyOpts.FlipX;
        }

        if (xyOpts.HasFlag(XyOpts.FlipY))
        {
            transform |= TextureTransform.FlippedY;
            xyOpts ^= XyOpts.FlipY;
        }

        if (xyOpts.HasFlag(XyOpts.SwapXY))
        {
            transform |= TextureTransform.Rotated;
            xyOpts ^= XyOpts.SwapXY;
            (xOffset, yOffset) = (yOffset, xOffset);
            textureWidth = ceilingTexture.Height;
            (textureHeightMask, textureWidthMask) = (textureWidthMask, textureHeightMask);
        }

        ref readonly uint ceilingTextureRef = ref _textures.GetBinaryRef<uint>(ceilingTexture.Texture, state.CeilingTexture.Palette, state.CeilingShade, transform);
        uint* screenPtr = (uint*)_buffer;

        Span<ushort> repeatedCount = new(scratch.RunsPtr + sectorFromX, sectorToX - sectorFromX + 1);
        repeatedCount.Fill((ushort)repeatedCount.Length);

        for (int x = sectorFromX; x <= sectorToX; x++)
        {
            RenderColumnStatus columnStatus = statusPtr[x];

            if (!columnStatus.CeilingRenderable)
            {
                repeatedCount[x - sectorFromX] = 0;
                continue;
            }

            int floorEndY = floorEnd[x];
            int ceilingStartY = ceilingStart[x];

            wallStartClampedPtr[x - sectorFromX] = SharedHelpers.Clamp(wallStartSloped[x], ceilingStartY, floorEndY);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        fixed (uint* texturePtr = &ceilingTextureRef)
        {
            RenderFloorOrCeilingColumn(in frame.EyeV, repeatedCount, screenPtr, texturePtr, sectorFromX, sectorToX, wallStartClampedPtr, ceilingStart + sectorFromX, width,
                yCeil, yOffset, xOffset, textureWidth,
                textureHeightMask, textureWidthMask, rotated, rSinV, rCosV, alignXV, alignYV, xyOpts, sector, in state, frame.Sectors.MirrorOf(sector), state.Settings.HasFlag(MapSectorSettings.SlopeCeiling) ? false : null,
                SlopeTextureStretch(rotated, state.Settings.HasFlag(MapSectorSettings.SlopeCeiling), state.CeilingSlope));
        }
    }

    [SkipLocalsInit]
    public void RenderFloorVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        RenderColumnStatus* statusPtr = _window.StatusPtr;
        int* wallEnd = _rows.BottomPtr;
        int* floorEnd = _window.FloorEndPtr;
        int* ceilingStart = _window.CeilingStartPtr;
        int* wallEndClampedPtr = scratch.RowsPtr;
        wallEndClampedPtr += sectorFromX;

        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        bool rotated = state.Settings.HasFlag(MapSectorSettings.RotateFloor);
        GameTextureInfo floorTexture = state.FloorTexture;
        int width = _pixelWidth;

        float yfloor = state.Floor - frame.Eye.Z;

        int textureWidth = floorTexture.Width;

        int textureHeightMask = floorTexture.Height - 1;
        int textureWidthMask = floorTexture.Width - 1;

        (float x1, float y1) = sector.FlatAlignPoint ?? sector.Walls[0].PointA;  // mirrored copies align to the real sector's point

        (float xOffset, float yOffset, XyOpts xyOpts) = _rules.DetermineOffsets(floorTexture);

        var transform = TextureTransform.Normal;

        if (xyOpts.HasFlag(XyOpts.FlipX))
        {
            transform |= TextureTransform.FlippedX;
            xyOpts ^= XyOpts.FlipX;
        }

        if (xyOpts.HasFlag(XyOpts.FlipY))
        {
            transform |= TextureTransform.FlippedY;
            xyOpts ^= XyOpts.FlipY;
        }

        if (xyOpts.HasFlag(XyOpts.SwapXY))
        {
            transform |= TextureTransform.Rotated;
            xyOpts ^= XyOpts.SwapXY;
            (xOffset, yOffset) = (yOffset, xOffset);
            textureWidth = floorTexture.Height;
            (textureHeightMask, textureWidthMask) = (textureWidthMask, textureHeightMask);
        }

        ref readonly uint floorTextureRef = ref _textures.GetBinaryRef<uint>(floorTexture.Texture, state.FloorTexture.Palette, state.FloorShade, transform);
        uint* screenPtr = (uint*)_buffer;

        Unsafe.SkipInit(out Vector<float> rSinV);
        Unsafe.SkipInit(out Vector<float> rCosV);
        Unsafe.SkipInit(out Vector<float> alignWallXV);
        Unsafe.SkipInit(out Vector<float> alignWallYV);

        if (rotated)
        {
            (float rSin, float rCos) = MathF.SinCos(state.FloorRotation!.Value);  // panning is in the wall frame, independent of where the wall sits

            rSinV = Vector.Create(rSin);
            rCosV = Vector.Create(rCos);
            alignWallXV = Vector.Create(x1);
            alignWallYV = Vector.Create(y1);
        }

        Span<ushort> repeatedCount = new(scratch.RunsPtr + sectorFromX, sectorToX - sectorFromX + 1);
        repeatedCount.Fill((ushort)repeatedCount.Length);

        for (int x = sectorFromX; x <= sectorToX; x++)
        {
            RenderColumnStatus columnStatus = statusPtr[x];

            if (!columnStatus.FloorRenderable)
            {
                repeatedCount[x - sectorFromX] = 0;
                continue;
            }

            int floorEndY = floorEnd[x];
            int ceilingStartY = ceilingStart[x];

            wallEndClampedPtr[x - sectorFromX] = SharedHelpers.Clamp(wallEnd[x], ceilingStartY, floorEndY);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        fixed (uint* texturePtr = &floorTextureRef)
        {
            RenderFloorOrCeilingColumn(in frame.EyeV, repeatedCount, screenPtr, texturePtr, sectorFromX, sectorToX, floorEnd + sectorFromX, wallEndClampedPtr, width,
                yfloor, yOffset, xOffset, textureWidth,
                textureHeightMask, textureWidthMask, rotated, rSinV, rCosV, alignWallXV, alignWallYV, xyOpts, sector, in state, frame.Sectors.MirrorOf(sector), state.Settings.HasFlag(MapSectorSettings.SlopeFloor) ? true : null,
                SlopeTextureStretch(rotated, state.Settings.HasFlag(MapSectorSettings.SlopeFloor), state.FloorSlope));
        }
    }

    [SkipLocalsInit]
    private void RenderFloorOrCeilingColumn(
        in EyeVectors eyeV,
        scoped ReadOnlySpan<ushort> repeatedCount,
        uint* screenPtr,
        uint* texturePtr,
        int sectorFrom, int sectorTo,
        int* floorTo,
        int* floorFrom,
        int width,
        float cameraPosition,
        float yOffset,
        float xOffset,
        int textureWidth,
        int textureHeightMask,
        int textureWidthMask,
        bool rotated,
        Vector<float> rSinV,
        Vector<float> rCosV,
        Vector<float> alignXV,
        Vector<float> alignYV,
        XyOpts xyOpts,
        MapSector sector,
        in SectorState state,
        MirrorInfo? mirror,
        bool? slopeFloor,
        float rotatedStretch
    )
    {
        Vector<int> textureWidthV = Vector.Create(textureWidth);
        Vector<int> textureHeightMaskV = Vector.Create(textureHeightMask);
        Vector<int> textureWidthMaskV = Vector.Create(textureWidthMask);
        // offsets are texels, added in map units before rounding so panning keeps sub-texel precision
        bool doubleSize = xyOpts.HasFlag(XyOpts.DoubleSize);
        float texelSize = doubleSize ? 2f : 1f;
        Vector<float> xOffSetV = Vector.Create(xOffset * texelSize);
        Vector<float> yOffSetV = Vector.Create(yOffset * texelSize);
        Vector<float> rotatedStretchV = Vector.Create(rotatedStretch);
        // Player height compared to ceiling/floor
        Vector<float> cameraPositionV = Vector.Create(cameraPosition);
        // Player Position
        Vector<float> pSinV = eyeV.Sin;
        Vector<float> pCosV = eyeV.Cos;
        Vector<float> pxV = eyeV.X;
        Vector<float> pyV = eyeV.Y;
        Vector<float> pzV = eyeV.Z;

        // textures are sampled in real map coordinates, so a mirrored view maps its coordinates back
        bool mirrored = mirror is not null;
        Matrix3x2 back = mirror?.InverseTransform ?? Matrix3x2.Identity;
        Vector<float> backM11V = Vector.Create(back.M11);
        Vector<float> backM12V = Vector.Create(back.M12);
        Vector<float> backM21V = Vector.Create(back.M21);
        Vector<float> backM22V = Vector.Create(back.M22);
        Vector<float> backM31V = Vector.Create(back.M31);
        Vector<float> backM32V = Vector.Create(back.M32);

        // X Map Position Multiplier
        Vector<int> widthDiv2V = Vector.Create(width >> 1) - Vector.CreateSequence(0, 1);
        Vector<float> xPosIncrV = Vector.Create(1f / (width * -EngineConstants.HeightToWidthRatio));
        int widthDiv2 = width >> 1;
        float xPosIncr = xPosIncrV[0];
        // For slopes
        Vector<float> nX, nY, nZ, pX, pY, pZ, dir_z;

        float* incrCachePtr = _rowDistances;

        CreateSlopeVectors(in state);

        for (int x = sectorFrom; x <= sectorTo;)
        {
            ushort count = repeatedCount[x - sectorFrom];

            if (count == 0)
            {
                x++;
                continue;
            }

            // Attempt horizontal rendering
            if (count >= Vector<int>.Count)
            {
                (int min_t, int max_t, int min_b, int max_b) = CalculateLaneTopBottoms(x - sectorFrom, floorFrom, floorTo,
                    out Vector<int> from, out Vector<int> to);

                if (min_b > max_t)
                {
                    RenderLine(x, to, from,
                        min_t, max_t, min_b, max_b);

                    x += Vector<int>.Count;

                    continue;
                }
            }

            while (count-- > 0)
            {
                int floorFromY = floorFrom[x - sectorFrom];
                int floorToY = floorTo[x - sectorFrom];

                float xMapPosMultiplierCache = (widthDiv2 - x) * xPosIncr;

                RenderColumn(floorToY, floorFromY, x, xMapPosMultiplierCache);
                x++;
            }
        }

        return;

        void RenderLine(
            int x,
            Vector<int> to, Vector<int> from,
            int min_t, int max_t, int min_b, int max_b
            )
        {
            Vector<float> diff = Vector.ConvertToSingle(widthDiv2V - Vector.Create(x));
            Vector<float> xMapPosMultiplierCacheV = diff * xPosIncrV;

            // render tops where there is no shared window
            if (min_t != max_t)
            {
                RenderColumnAngleTop(min_t, max_t, from, x, xMapPosMultiplierCacheV);
            }

            for (int y = max_t, screenIndex = y * width + x; y < min_b; y++, screenIndex += width)
            {
                uint* screenTexPtr = screenPtr + screenIndex;

                Vector<int> textureIndex = GetXyFromScreenSpace(Vector.Create(*(incrCachePtr + y)), xMapPosMultiplierCacheV);
                Vector<uint> gathered = Vector.Gather(texturePtr, textureIndex);
                gathered.Store(screenTexPtr);
            }

            // render bottoms where there is no shared window
            if (min_b != max_b)
            {
                RenderColumnAngleBottom(min_b, max_b, to, x, xMapPosMultiplierCacheV);
            }
        }

        void RenderColumnAngleBottom(
            int floorFromY,
            int floorToY,
            Vector<int> toV,
            int xStart,
            Vector<float> xMapPosMultV)
        {
            uint* screenTexPtr = screenPtr + floorFromY * width + xStart;

            for (int y = floorFromY; y < floorToY; y++)
            {
                Vector<float> incrementVector = Vector.Create(*(incrCachePtr + y));
                Vector<int> textureIndexV = GetXyFromScreenSpace(incrementVector, xMapPosMultV);

                Vector<int> yV = Vector.Create(y);
                Vector<int> mask = Vector.GreaterThan(toV, yV);
                Vector<int> gathered = Vector.Gather((int*)texturePtr, textureIndexV);
                Vector.MaskStore((int*)screenTexPtr, mask, gathered);

                screenTexPtr += width;
            }
        }

        void RenderColumnAngleTop(
            int min_t,
            int max_t,
            Vector<int> fromV,
            int xStart,
            Vector<float> xMapPosMultV)
        {
            uint* screenTexPtr = screenPtr + min_t * width + xStart;

            for (int y = min_t; y < max_t; y++)
            {
                Vector<float> incrementVector = Vector.Create(*(incrCachePtr + y));
                Vector<int> textureIndexV = GetXyFromScreenSpace(incrementVector, xMapPosMultV);

                Vector<int> yV = Vector.Create(y);
                Vector<int> mask = Vector.LessThanOrEqual(fromV, yV);
                Vector<int> gathered = Vector.Gather((int*)texturePtr, textureIndexV);
                Vector.MaskStore((int*)screenTexPtr, mask, gathered);

                screenTexPtr += width;
            }
        }

        void RenderColumn(
            int floorToY, int floorFromY, int x, float xMapPosMultiplier)
        {
            int screenIndex = floorFromY * width + x;

            uint* screenTexPtr = screenPtr + screenIndex;
            Vector<float> xMapPosMultiplierV = Vector.Create(xMapPosMultiplier);

            int columnHeight = floorToY - floorFromY;
            int rem = columnHeight & (Vector<int>.Count - 1);

            Vector<float> incrementVector = Vector.Load(incrCachePtr + floorFromY);

            if (columnHeight != rem)
            {
                floorToY -= rem;

                uint* toScalePtr = screenPtr + floorToY * width + x;

                uint* cur = screenTexPtr;

                while (cur != toScalePtr)
                {
                    Vector<int> textureIndex = GetXyFromScreenSpace(incrementVector, xMapPosMultiplierV);

                    Vector<uint> gathered = Vector.Gather(texturePtr, textureIndex);

                    for (int i = 0; i < Vector<int>.Count; i++)
                    {
                        *cur = gathered[i];
                        cur += width;
                    }

                    floorFromY += Vector<float>.Count;
                    incrementVector = Vector.Load(incrCachePtr + floorFromY);
                }

                screenTexPtr = cur;
            }

            if (rem != 0)
            {
                Vector<int> textureIndexV = GetXyFromScreenSpace(incrementVector, xMapPosMultiplierV);

                for (int i = 0; i < rem; i++)
                {
                    int textureIndex = textureIndexV[i];
                    *screenTexPtr = texturePtr[textureIndex];
                    screenTexPtr += width;
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Vector<int> GetXyFromScreenSpace(
            Vector<float> incrementVector,
            Vector<float> xMapPosMultiplierV
        )
        {
            Vector<float> yMapPos = cameraPositionV * incrementVector;
            Vector<float> xMapPos = yMapPos * xMapPosMultiplierV;

            if (slopeFloor is not null)
            {
                // direction vector
                Vector<float> dir_x = -xMapPos;
                Vector<float> dir_y = -yMapPos;

                // Vectorized intersection for the whole vector lane
                SlopeMath.FindIntersectionVectorZero(nX, nY, nZ, pX, pY, pZ, pzV,
                    dir_x, dir_y, dir_z,
                    out xMapPos, out yMapPos);
            }

            (xMapPos, yMapPos) = VectorGeometry.RotateVertexBack(xMapPos, yMapPos, pSinV, pCosV, pxV, pyV);

            if (mirrored)
            {
                Vector<float> realX = Vector.FusedMultiplyAdd(yMapPos, backM21V, Vector.FusedMultiplyAdd(xMapPos, backM11V, backM31V));
                Vector<float> realY = Vector.FusedMultiplyAdd(yMapPos, backM22V, Vector.FusedMultiplyAdd(xMapPos, backM12V, backM32V));

                xMapPos = realX;
                yMapPos = realY;
            }

            if (rotated)
            {
                xMapPos -= alignXV;
                yMapPos -= alignYV;

                Vector<float> xMapPosSR = Vector.FusedMultiplyAdd(xMapPos, rCosV, -yMapPos * rSinV);
                Vector<float> yMapPosSR = Vector.FusedMultiplyAdd(xMapPos, rSinV, yMapPos * rCosV);

                xMapPos = xMapPosSR;
                yMapPos = yMapPosSR * rotatedStretchV;
            }

            Vector<int> _y1 = Vector.ConvertToInt32Native(yMapPos + yOffSetV);
            Vector<int> _x1 = Vector.ConvertToInt32Native(xMapPos + xOffSetV);

            if (doubleSize)
            {
                _y1 >>= 1;
                _x1 >>= 1;
            }

            _y1 &= textureHeightMaskV;
            _x1 &= textureWidthMaskV;

            return _y1 * textureWidthV + _x1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void CreateSlopeVectors(in SectorState state)
        {
            if (slopeFloor is { } slopeFloorBoolean)
            {
                (var planePoint, var planeNormal) = slopeFloorBoolean ? ViewSlopeMath.CalculatePlaneNormalFloor(sector, in state, _wallFrames)
                    : ViewSlopeMath.CalculatePlaneNormalCeil(sector, in state, _wallFrames);

                // Convert scalar plane data into vectors
                nX = Vector.Create(planeNormal.X);
                nY = Vector.Create(planeNormal.Y);
                nZ = Vector.Create(planeNormal.Z);
                pX = Vector.Create(planePoint.X);
                pY = Vector.Create(planePoint.Y);
                pZ = Vector.Create(planePoint.Z);

                if (cameraPosition == 0)
                {
                    dir_z = pzV;
                    cameraPositionV = -pzV;
                }
                else
                {
                    dir_z = pzV - Vector.Create(slopeFloorBoolean ? state.Floor : state.Ceiling);
                }
            }
            else
            {
                Unsafe.SkipInit(out nX);
                Unsafe.SkipInit(out nY);
                Unsafe.SkipInit(out nZ);
                Unsafe.SkipInit(out pX);
                Unsafe.SkipInit(out pY);
                Unsafe.SkipInit(out pZ);
                Unsafe.SkipInit(out dir_z);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (int min_t, int max_t, int min_b, int max_b) CalculateLaneTopBottoms(
        int x, int* from, int* to, out Vector<int> fromVec, out Vector<int> toVec)
    {
        from += x;
        to += x;

        if (Vector<int>.Count == Vector256<int>.Count)
        {
            Vector256<int> fromV = Vector256.Load(from);
            Vector256<int> toV = Vector256.Load(to);

            (int min_t, int max_t) = MinMax.GetMinMaxValue(fromV);
            (int min_b, int max_b) = MinMax.GetMinMaxValue(toV);

            fromVec = fromV.AsVector();
            toVec = toV.AsVector();

            return (min_t, max_t, min_b, max_b);
        }
        else if (Vector<int>.Count == Vector128<int>.Count)
        {
            Vector128<int> fromV = Vector128.Load(from);
            Vector128<int> toV = Vector128.Load(to);

            (int min_t, int max_t) = MinMax.GetMinMaxValue(fromV);
            (int min_b, int max_b) = MinMax.GetMinMaxValue(toV);

            fromVec = fromV.AsVector();
            toVec = toV.AsVector();

            return (min_t, max_t, min_b, max_b);
        }
        else
        {
            int min_t = int.MaxValue, max_t = int.MinValue;
            int min_b = int.MaxValue, max_b = int.MinValue;

            // compute per-lane tops/bottoms
            for (int i = 0; i < Vector<int>.Count; i++)
            {
                int top = from[i];
                min_t = MinMax.Min(min_t, top);
                max_t = MinMax.Max(max_t, top);

                int bottom = to[i];
                min_b = MinMax.Min(min_b, bottom);
                max_b = MinMax.Max(max_b, bottom);
            }

            fromVec = Vector.Load(from);
            toVec = Vector.Load(to);

            return (min_t, max_t, min_b, max_b);
        }
    }
}
