using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Tooling;
using RenderingEngine.Geometry;

namespace RenderingEngine.Rendering.Pixels;

// AI Assisted
internal unsafe interface ICoreRenderer<T>
    where T : IDrawPixel
{
    public static void RenderFloorOrCeilingSprite
    (
        float* incrCachePtr,
        ushort* repeatedCount,
        uint* screenPtr,
        uint* texturePtr,
        int from, int to,
        int* fromYPtr,
        int* toYPtr,
        int width,
        float cameraPosition,
        int yOffset,
        int xOffset,
        int textureWidth,
        int textureHeightMask,
        int textureWidthMask,
        bool rotated,
        Vector<float> rSinV,
        Vector<float> rCosV,
        Vector<float> alignXV,
        Vector<float> alignYV,
        Vector<float> xScaleV,
        Vector<float> yScaleV,
        Vector<float> pSinV,
        Vector<float> pCosV,
        Vector<float> pxV,
        Vector<float> pyV
    )
    {
        Vector<int> textureWidthV = Vector.Create(textureWidth);
        Vector<int> textureHeightMaskV = Vector.Create(textureHeightMask);
        Vector<int> textureWidthMaskV = Vector.Create(textureWidthMask);
        Vector<int> xOffSetV = Vector.Create(xOffset);
        Vector<int> yOffSetV = Vector.Create(yOffset);
        // Player height compared to ceiling/floor
        Vector<float> cameraPositionV = Vector.Create(cameraPosition);
        Vector<int> widthDiv2V = Vector.Create(width >> 1) - Vector.CreateSequence(0, 1);
        Vector<float> xPosIncrV = Vector.Create(1f / (width * -EngineConstants.HeightToWidthRatio));

        for (int x = from; x <= to;)
        {
            ushort count = repeatedCount[x - from];

            if (count == 0)
            {
                x++;
                continue;
            }

            // Attempt horizontal rendering
            if (count >= Vector<int>.Count)
            {
                Vector<int> fromV = Vector.Load(fromYPtr + x);
                Vector<int> toV = Vector.Load(toYPtr + x);

                (int min_t, int max_t, int min_b, int max_b) = CalculateLaneTopBottoms(fromV, toV);

                if (min_b > max_t)
                {
                    RenderLine(x, toV, fromV,
                        min_t, max_t, min_b, max_b);

                    x += Vector<int>.Count;
                    continue;
                }
            }

            while (count-- > 0)
            {
                int clampedFromY = fromYPtr[x];
                int clampedToY = toYPtr[x];

                int widthDiv2 = width >> 1;
                float xMapPosMultiplierCache = (widthDiv2 - x) * xPosIncrV[0];

                RenderColumn(clampedFromY, clampedToY, x, xMapPosMultiplierCache);
                x++;
            }
        }

        return;

        void RenderLine(
            int x,
            Vector<int> toV, Vector<int> fromV,
            int min_t, int max_t, int min_b, int max_b
            )
        {
            Vector<float> diff = Vector.ConvertToSingle(widthDiv2V - Vector.Create(x));
            Vector<float> xMapPosMultiplierCacheV = diff * xPosIncrV;

            // render tops where there is no shared window
            if (min_t != max_t)
            {
                RenderColumnAngleTop(min_t, max_t, fromV, x);
            }

            for (int y = max_t, screenIndex = y * width + x; y < min_b; y++, screenIndex += width)
            {
                Vector<float> incrementVector = Vector.Create(*(incrCachePtr + y));
                Vector<int> textureIndex = GetXyFromScreenSpace(incrementVector, xMapPosMultiplierCacheV);

                uint* screenTexPtr = screenPtr + screenIndex;

                Vector<uint> gathered = Vector.Gather(texturePtr, textureIndex);
                T.DrawLine(screenTexPtr, gathered);
            }

            // render bottoms where there is no shared window
            if (min_b != max_b)
            {
                RenderColumnAngleBottom(min_b, max_b, toV, x);
            }
        }

        void RenderColumnAngleBottom(
            int floorFromY,
            int floorToY,
            Vector<int> toV,
            int xStart)
        {
            uint* screenTexPtr = screenPtr + floorFromY * width + xStart;
            Vector<float> diff = Vector.ConvertToSingle(widthDiv2V - Vector.Create(xStart));
            Vector<float> xMapPosMultiplierCacheV = diff * xPosIncrV;

            for (int y = floorFromY; y < floorToY; y++)
            {
                Vector<uint> maskV = Vector.GreaterThan(toV.As<int, uint>(), Vector.Create((uint)y));
                Vector<float> incrementVector = Vector.Create(*(incrCachePtr + y));
                Vector<int> textureIndexV = GetXyFromScreenSpace(incrementVector, xMapPosMultiplierCacheV);

                Vector<uint> gathered = Vector.GatherMask(
                    texturePtr,
                    textureIndexV,
                    maskV);

                T.DrawLine(screenTexPtr, gathered, maskV);

                screenTexPtr += width;
            }
        }

        void RenderColumnAngleTop(
            int min_t,
            int max_t,
            Vector<int> fromV,
            int xStart)
        {
            uint* screenTexPtr = screenPtr + min_t * width + xStart;
            Vector<float> diff = Vector.ConvertToSingle(widthDiv2V - Vector.Create(xStart));
            Vector<float> xMapPosMultiplierCacheV = diff * xPosIncrV;

            for (int y = min_t; y < max_t; y++)
            {
                Vector<uint> maskV = Vector.GreaterThanOrEqual(Vector.Create((uint)y), fromV.As<int, uint>());
                Vector<float> incrementVector = Vector.Create(*(incrCachePtr + y));
                Vector<int> textureIndexV = GetXyFromScreenSpace(incrementVector, xMapPosMultiplierCacheV);
                Vector<uint> gathered = Vector.GatherMask(
                    texturePtr,
                    textureIndexV,
                    maskV);

                T.DrawLine(screenTexPtr, gathered, maskV);

                screenTexPtr += width;
            }
        }

        void RenderColumn(int floorFromY, int floorToY, int x, float xMapPosMultiplier)
        {
            int rem = (floorToY - floorFromY) & (Vector<int>.Count - 1);
            floorToY -= rem;

            Vector<float> incrementVector = Vector.Load(incrCachePtr + floorFromY);
            Vector<float> xMapPosMultiplierV = Vector.Create(xMapPosMultiplier);
            Vector<int> textureIndex;

            uint* screenTex = screenPtr + floorFromY * width + x;
            uint* toScalePtr = screenPtr + floorToY * width + x;

            while (screenTex != toScalePtr)
            {
                textureIndex = GetXyFromScreenSpace(incrementVector, xMapPosMultiplierV);
                Vector<uint> gathered = Vector.Gather(texturePtr, textureIndex);

                for (int i = 0; i < Vector<int>.Count; i++, screenTex += width)
                {
                    uint tex = gathered[i];
                    T.Draw(screenTex, tex);
                }

                floorFromY += Vector<float>.Count;
                incrementVector = Vector.Load(incrCachePtr + floorFromY);
            }

            if (rem <= 0)
            {
                return;
            }

            textureIndex = GetXyFromScreenSpace(incrementVector, xMapPosMultiplierV);

            for (int i = 0; i < rem; i++, screenTex += width)
            {
                uint tex = *(texturePtr + textureIndex[i]);

                T.Draw(screenTex, tex);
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

            (xMapPos, yMapPos) = Geometry2D.RotateVertexBack(xMapPos, yMapPos, pSinV, pCosV, pxV, pyV);

            if (rotated)
            {
                xMapPos -= alignXV;
                yMapPos -= alignYV;

                Vector<float> xMapPosSR = Vector.FusedMultiplyAdd(xMapPos, rCosV, -yMapPos * rSinV);
                Vector<float> yMapPosSR = Vector.FusedMultiplyAdd(xMapPos, rSinV, yMapPos * rCosV);

                xMapPos = xMapPosSR;
                yMapPos = yMapPosSR;
            }

            Vector<int> _y1 = Vector.ConvertToInt32Native(yMapPos * yScaleV);
            Vector<int> _x1 = Vector.ConvertToInt32Native(xMapPos * xScaleV);

            _y1 = (_y1 + yOffSetV) & textureHeightMaskV;
            _x1 = (_x1 + xOffSetV) & textureWidthMaskV;

            return _y1 * textureWidthV + _x1;
        }
    }

    public static void RenderSpriteHorizontally(
        int spriteFromX, int spriteToX,
        uint width,
        ushort* repeatedCount,
        uint* texturePtr,
        uint* screenPtr,
        uint* portalFromClampedPtr,
        uint* portalToClampedPtr,
        uint* textureXLocationPtr,
        uint* textureYLocationPtr,
        uint* textureYIncrementPtr
        )
    {
        if (Sse.IsSupported)
        {
            Sse.Prefetch2(texturePtr);
        }

        for (int x = spriteFromX; x <= spriteToX;)
        {
            ushort count = repeatedCount[x - spriteFromX];

            if (count == 0)
            {
                x++;
                continue;
            }

            uint* clampedFromY = portalFromClampedPtr + x;
            uint* clampedToY = portalToClampedPtr + x;
            uint* textureXPos = textureXLocationPtr + x;
            uint* textureYPos = textureYLocationPtr + x;
            uint* textureYIncr = textureYIncrementPtr + x;

            if (LaneAlignment.IsAligned(x, Vector<uint>.Count))
            {
                RenderMultipleHorizontalLines<AlignedMemory>(count, width, (uint)x, clampedFromY, clampedToY, textureYPos, textureYIncr, screenPtr, textureXPos, texturePtr);
            }
            else
            {
                RenderMultipleHorizontalLines<UnalignedMemory>(count, width, (uint)x, clampedFromY, clampedToY, textureYPos, textureYIncr, screenPtr, textureXPos, texturePtr);
            }

            x += count;
        }
    }

    public static void RenderMultipleHorizontalLines<I>(
        uint count,
        uint width,
        uint x,
        uint* startY,
        uint* endY,
        uint* textureYPos_u,
        uint* textureYIncr_u,
        uint* screenPtr,
        uint* texturePos,
        uint* textureBuffer
        )
        where I : IMemoryAlignment
    {
        uint vectorColumns = count - (count & ((uint)Vector<uint>.Count - 1U));

        for (uint i = 0; i < vectorColumns; i += (uint)Vector<uint>.Count)
        {
            RenderStrip(i);
        }

        for (uint i = vectorColumns; i < count; i++)
        {
            RenderColumn(i);
        }

        return;

        // walks down a vector wide strip, so the texture positions stay in registers
        void RenderStrip(uint i)
        {
            Vector<uint> startYV = I.Load(startY + i);
            Vector<uint> endYV = I.Load(endY + i);
            Vector<uint> texturePosV = I.Load(texturePos + i);
            Vector<uint> textureYIncrV = I.Load(textureYIncr_u + i);
            Vector<uint> textureYPosV = I.Load(textureYPos_u + i);

            (int min_t, int max_t, int min_b, int max_b) = CalculateLaneTopBottoms(startYV.As<uint, int>(), endYV.As<uint, int>());

            uint* screenIndexPtr = screenPtr + (uint)min_t * width + x + i;

            if (max_t >= min_b)
            {
                // no row is shared by all columns
                _ = RenderUnevenRows(screenIndexPtr, width, textureBuffer, min_t, max_b, startYV, endYV, texturePosV, textureYIncrV, ref textureYPosV);
            }
            else
            {
                screenIndexPtr = RenderUnevenRows(screenIndexPtr, width, textureBuffer, min_t, max_t, startYV, endYV, texturePosV, textureYIncrV, ref textureYPosV);

                for (int y = max_t; y < min_b; y++, screenIndexPtr += width)
                {
                    Vector<uint> texelIndexV = (textureYPosV >> 16) + texturePosV;
                    T.DrawLine(screenIndexPtr, Vector.Gather(textureBuffer, texelIndexV.As<uint, int>()));
                    textureYPosV += textureYIncrV;
                }

                _ = RenderUnevenRows(screenIndexPtr, width, textureBuffer, min_b, max_b, startYV, endYV, texturePosV, textureYIncrV, ref textureYPosV);
            }

            I.Store(textureYPos_u + i, textureYPosV);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static uint* RenderUnevenRows(
            uint* screenIndexPtr, uint width, uint* textureBuffer,
            int fromY, int toY,
            Vector<uint> startYV, Vector<uint> endYV,
            Vector<uint> texturePosV, Vector<uint> textureYIncrV,
            ref Vector<uint> textureYPosRefV)
        {
            for (int y = fromY; y < toY; y++, screenIndexPtr += width)
            {
                Vector<uint> yV = Vector.Create((uint)y);
                Vector<uint> maskV = Vector.LessThanOrEqual(startYV, yV) & Vector.GreaterThan(endYV, yV);
                Vector<uint> texelIndexV = (textureYPosRefV >> 16) + texturePosV;

                T.DrawLine(screenIndexPtr, Vector.GatherMask(textureBuffer, texelIndexV.As<uint, int>(), maskV), maskV);
                textureYPosRefV += maskV & textureYIncrV;
            }

            return screenIndexPtr;
        }

        void RenderColumn(uint i)
        {
            uint toY = endY[i];
            uint textureYPos = textureYPos_u[i];
            uint textureYIncr = textureYIncr_u[i];
            uint* textureColumnPtr = textureBuffer + texturePos[i];
            uint* screenIndexPtr = screenPtr + startY[i] * width + x + i;

            for (uint y = startY[i]; y < toY; y++, screenIndexPtr += width)
            {
                T.Draw(screenIndexPtr, textureColumnPtr[textureYPos >> 16]);
                textureYPos += textureYIncr;
            }

            textureYPos_u[i] = textureYPos;
        }
    }

    public static (int min_t, int max_t, int min_b, int max_b) CalculateLaneTopBottoms(Vector<int> from, Vector<int> to)
    {
        if (Vector<int>.Count == Vector256<int>.Count)
        {
            Vector256<int> fromV = from.AsVector256();
            Vector256<int> toV = to.AsVector256();

            (int min_t, int max_t) = MinMax.GetMinMaxValue(fromV);
            (int min_b, int max_b) = MinMax.GetMinMaxValue(toV);

            return (min_t, max_t, min_b, max_b);
        }
        else if (Vector<int>.Count == Vector128<int>.Count)
        {
            Vector128<int> fromV = from.AsVector128();
            Vector128<int> toV = to.AsVector128();

            (int min_t, int max_t) = MinMax.GetMinMaxValue(fromV);
            (int min_b, int max_b) = MinMax.GetMinMaxValue(toV);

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

            return (min_t, max_t, min_b, max_b);
        }
    }
}
