using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Tooling;
using RenderingEngine.Geometry;

namespace RenderingEngine.Rendering.Pixels;

/// <summary>
/// For rendering textures without Y (vertical) tiling.
/// </summary>
/// <typeparam name="T">How each pixel, or pixel line, is drawn</typeparam>
internal static unsafe class CoreRendererForUntiledTextures<T>
    where T : IDrawPixel
{
    public static void RenderWall(
        int spriteFromX, int spriteToX,
        uint width, int textureHeight,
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

            Debug.Assert(*clampedFromY < *clampedToY);

            if (Vector256.IsHardwareAccelerated && count >= Vector256<uint>.Count)
            {
                if (LaneAlignment.IsAligned(x, Vector256<uint>.Count))
                {
                    RenderMultipleWallLinesV256<AlignedMemory>(
                        width,
                        (uint)x,
                        textureHeight,
                        clampedFromY,
                        clampedToY,
                        textureYPos,
                        textureYIncr,
                        screenPtr,
                        textureXPos,
                        texturePtr
                    );
                }
                else
                {
                    RenderMultipleWallLinesV256<UnalignedMemory>(
                        width,
                        (uint)x,
                        textureHeight,
                        clampedFromY,
                        clampedToY,
                        textureYPos,
                        textureYIncr,
                        screenPtr,
                        textureXPos,
                        texturePtr
                    );
                }

                x += Vector256<uint>.Count;
                continue;
            }

            if (Vector128.IsHardwareAccelerated && count >= Vector128<uint>.Count)
            {
                if (LaneAlignment.IsAligned(x, Vector128<uint>.Count))
                {
                    RenderMultipleWallLinesV128<AlignedMemory>(
                        width,
                        (uint)x,
                        textureHeight,
                        clampedFromY,
                        clampedToY,
                        textureYPos,
                        textureYIncr,
                        screenPtr,
                        textureXPos,
                        texturePtr
                    );
                }
                else
                {
                    RenderMultipleWallLinesV128<UnalignedMemory>(
                        width,
                        (uint)x,
                        textureHeight,
                        clampedFromY,
                        clampedToY,
                        textureYPos,
                        textureYIncr,
                        screenPtr,
                        textureXPos,
                        texturePtr
                    );
                }

                x += Vector128<uint>.Count;
                continue;
            }

            RenderMultipleWallLines(
                count,
                width,
                (uint)x,
                textureHeight,
                clampedFromY,
                clampedToY,
                textureYPos,
                textureYIncr,
                screenPtr,
                textureXPos,
                texturePtr
            );

            x += count;
        }
    }

    public static void RenderMultipleWallLinesV256<I>(
        uint width,
        uint x,
        int textureHeight,
        uint* startY,
        uint* endY,
        uint* textureYPos_u,
        uint* textureYIncr_u,
        uint* screenPtr,
        uint* texturePos,
        uint* textureBuffer
    )
        where I: IMemoryAlignment
    {
        Vector256<uint> startYV = I.Load256(startY);
        Vector256<uint> endYV = I.Load256(endY);
        Vector256<uint> textureYIncr_uV = I.Load256(textureYIncr_u);

        (uint min_t, uint max_t) = MinMax.GetMinMaxValue(startYV);
        (uint min_b, uint max_b) = MinMax.GetMinMaxValue(endYV);

        Vector256<uint> textureHeightV = Vector256.Create((uint)textureHeight);

        Vector256<uint> textureXPosV = I.Load256(texturePos);
        Vector256<uint> textureYPos_uV = I.Load256(textureYPos_u);

        uint* screenIndexPtr = screenPtr + min_t * width + x;

        if (min_b <= max_t)
        {
            for (uint y = min_t; y < max_b; y++, screenIndexPtr += width)
            {
                Vector256<uint> yV = Vector256.Create(y);
                Vector256<uint> maskV = Vector256.LessThanOrEqual(startYV, yV) & Vector256.GreaterThan(endYV, yV);

                Vector256<uint> texelIndexV = textureXPosV + WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);

                Vector256<uint> gathered = Vector256.GatherMask(
                    textureBuffer,
                    texelIndexV.AsInt32(),
                    maskV.As<uint, int>()
                );

                T.DrawLine(screenIndexPtr, gathered, maskV);

                textureYPos_uV += maskV & textureYIncr_uV;
            }

            return;
        }

        // render tops where there is no shared window
        if (min_t != max_t)
        {
            RenderTops();
        }

        if (min_b > max_t)
        {
            // prepare for the shared vertical window
            uint* screenIndexPtrEnd = screenPtr + (min_b * width + x);

            while (screenIndexPtr < screenIndexPtrEnd)
            {
                Vector256<uint> texelIndexV = WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);
                texelIndexV += textureXPosV;

                Vector256<uint> gathered = Vector256.Gather(
                    textureBuffer,
                    texelIndexV.AsInt32()
                );

                T.DrawLine(screenIndexPtr, gathered);

                textureYPos_uV += textureYIncr_uV;
                screenIndexPtr += width;
            }
        }

        // render bottoms where there is no shared window
        if (min_b == max_b)
        {
            return;
        }

        RenderBottoms();

        return;

        void RenderTops()
        {
            for (uint y = min_t; y < max_t; y++)
            {
                Vector256<uint> texelIndexV = WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);
                texelIndexV += textureXPosV;

                Vector256<uint> maskV = Vector256.LessThanOrEqual(startYV, Vector256.Create(y));

                Vector256<uint> gathered = Vector256.GatherMask(
                    textureBuffer,
                    texelIndexV.AsInt32(),
                    maskV.As<uint, int>()
                );

                T.DrawLine(screenIndexPtr, gathered, maskV);

                textureYPos_uV += maskV & textureYIncr_uV;
                screenIndexPtr += width;
            }
        }

        void RenderBottoms()
        {
            for (uint y = min_b; y < max_b; y++)
            {
                Vector256<uint> texelIndexV = WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);
                texelIndexV += textureXPosV;

                Vector256<uint> maskV = Vector256.GreaterThan(endYV, Vector256.Create(y));

                Vector256<uint> gathered = Vector256.GatherMask(
                    textureBuffer,
                    texelIndexV.AsInt32(),
                    maskV.As<uint, int>()
                );

                T.DrawLine(screenIndexPtr, gathered, maskV);

                textureYPos_uV += maskV & textureYIncr_uV;
                screenIndexPtr += width;
            }
        }
    }
    public static void RenderMultipleWallLinesV128<I>(
        uint width,
        uint x,
        int textureHeight,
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
        Vector128<uint> startYV = I.Load128(startY);
        Vector128<uint> endYV = I.Load128(endY);
        Vector128<uint> textureYIncr_uV = I.Load128(textureYIncr_u);

        (uint min_t, uint max_t) = MinMax.GetMinMaxValue(startYV);
        (uint min_b, uint max_b) = MinMax.GetMinMaxValue(endYV);

        uint* screenIndexPtr = screenPtr + min_t * width + x;

        Vector128<uint> textureHeightV = Vector128.Create((uint)textureHeight);
        Vector128<uint> textureYPos_uV = I.Load128(textureYPos_u);
        Vector128<uint> textureXPosV = I.Load128(texturePos);

        if (min_b <= max_t)
        {
            for (uint y = min_t; y < max_b; y++, screenIndexPtr += width)
            {
                Vector128<uint> yV = Vector128.Create(y);
                Vector128<uint> maskV = Vector128.LessThanOrEqual(startYV, yV) & Vector128.GreaterThan(endYV, yV);

                Vector128<uint> texelIndexV = textureXPosV + WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);

                Vector128<uint> gathered = Vector128.GatherMask(
                    textureBuffer,
                    texelIndexV.AsInt32(),
                    maskV.As<uint, int>()
                );

                T.DrawLine(screenIndexPtr, gathered, maskV);

                textureYPos_uV += maskV & textureYIncr_uV;
            }

            return;
        }

        // render tops where there is no shared window
        if (min_t != max_t)
        {
            RenderTops();
        }

        if (min_b > max_t)
        {
            // prepare for the shared vertical window
            uint* screenIndexPtrEnd = screenPtr + (min_b * width + x);

            while (screenIndexPtr < screenIndexPtrEnd)
            {
                Vector128<uint> texelIndexV = WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);
                texelIndexV += textureXPosV;

                Vector128<uint> gathered = Vector128.Gather(
                    textureBuffer,
                    texelIndexV.AsInt32()
                );

                T.DrawLine(screenIndexPtr, gathered);

                textureYPos_uV += textureYIncr_uV;
                screenIndexPtr += width;
            }
        }

        // render bottoms where there is no shared window
        if (min_b == max_b)
        {
            return;
        }

        RenderBottoms();

        return;

        void RenderTops()
        {
            for (uint y = min_t; y < max_t; y++)
            {
                Vector128<uint> texelIndexV = WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);
                texelIndexV += textureXPosV;

                Vector128<uint> maskV = Vector128.LessThanOrEqual(startYV, Vector128.Create(y));

                Vector128<uint> gathered = Vector128.GatherMask(
                    textureBuffer,
                    texelIndexV.AsInt32(),
                    maskV.As<uint, int>()
                );

                T.DrawLine(screenIndexPtr, gathered, maskV);

                textureYPos_uV += maskV & textureYIncr_uV;
                screenIndexPtr += width;
            }
        }

        void RenderBottoms()
        {
            for (uint y = min_b; y < max_b; y++)
            {
                Vector128<uint> texelIndexV = WrapTextureIndex(textureYPos_uV >> 16, textureHeightV);
                texelIndexV += textureXPosV;

                Vector128<uint> maskV = Vector128.GreaterThan(endYV, Vector128.Create(y));
                Vector128<uint> gathered = Vector128.GatherMask(
                    textureBuffer,
                    texelIndexV.AsInt32(),
                    maskV.As<uint, int>()
                );

                T.DrawLine(screenIndexPtr, gathered, maskV);

                textureYPos_uV += maskV & textureYIncr_uV;
                screenIndexPtr += width;
            }
        }
    }

    public static void RenderMultipleWallLines(
        uint count,
        uint width,
        uint x,
        int textureHeight,
        uint* startY,
        uint* endY,
        uint* textureYPos_u,
        uint* textureYIncr_u,
        uint* screenPtr,
        uint* texturePos,
        uint* textureBuffer
        )
    {
        // each line can start and end at different y positions
        // so we determine the window where all lines can be rendered at once
        uint min_t = int.MaxValue, max_t = 0;
        uint min_b = int.MaxValue, max_b = 0;

        for (int i = 0; i < count; i++)
        {
            uint top = *(startY + i);
            min_t = Math.Min(min_t, top);
            max_t = Math.Max(max_t, top);

            uint bottom = *(endY + i);
            min_b = Math.Min(min_b, bottom);
            max_b = Math.Max(max_b, bottom);
        }

        if (min_b <= max_t)
        {
            for (uint i = 0; i < count; i++, x++)
            {
                uint textureYPos = *(textureYPos_u + i);
                uint incr = *(textureYIncr_u + i);
                uint top = *(startY + i);
                uint bottom = *(endY + i);

                RenderWallColumn(width, x, textureHeight, top, bottom, textureYPos, incr, screenPtr,
                    textureBuffer + *(texturePos + i));
            }

            return;
        }

        // render tops of each line where there is no shared window
        if (min_t < max_t)
        {
            for (uint i = 0; i < count; i++)
            {
                uint top = *(startY + i);

                if (top >= max_t)
                {
                    continue;
                }

                uint* textureYPos = textureYPos_u + i;
                uint incr = *(textureYIncr_u + i);

                uint xi = x + i;

                *textureYPos = RenderWallColumn2(width, xi, textureHeight, top, max_t, *textureYPos, incr, screenPtr,
                    textureBuffer + *(texturePos + i));
            }
        }

        // shared window
        if (min_b > max_t)
        {
            uint* screenIndexPtr = screenPtr + max_t * width + x;
            uint* screenIndexPtrEnd = screenPtr + min_b * width + x;

            // go down the column set
            while (screenIndexPtr < screenIndexPtrEnd)
            {
                // horizontally draw the texture
                for (int i = 0; i < count; i++)
                {
                    uint* textureXPos = textureYPos_u + i;
                    uint texelIndex = WrapTextureIndex(*textureXPos >> 16, textureHeight);
                    texelIndex += *(texturePos + i);

                    uint pixel = *(textureBuffer + texelIndex);

                    T.Draw(screenIndexPtr, pixel);

                    *textureXPos += *(textureYIncr_u + i);
                    screenIndexPtr++;
                }

                screenIndexPtr += width - count;
            }
        }

        // render bottoms of each line where there is no shared window
        if (min_b >= max_b)
        {
            return;
        }

        for (uint i = 0; i < count; i++, x++)
        {
            uint bottom = *(endY + i);

            if (bottom <= min_b)
            {
                continue;
            }

            uint textureYPos = *(textureYPos_u + i);
            uint incr = *(textureYIncr_u + i);

            RenderWallColumn(width, x, textureHeight, min_b, bottom, textureYPos, incr, screenPtr,
                textureBuffer + *(texturePos + i));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint WrapTextureIndex(uint rawIndex, int textureHeight)
    {
        return rawIndex >= (uint)textureHeight ? rawIndex - (uint)textureHeight : rawIndex;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<uint> WrapTextureIndex(Vector256<uint> rawIndexV, Vector256<uint> textureHeightV)
    {
        Vector256<uint> overV = Vector256.GreaterThanOrEqual(rawIndexV, textureHeightV);
        return rawIndexV - (overV & textureHeightV);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<uint> WrapTextureIndex(Vector128<uint> rawIndexV, Vector128<uint> textureHeightV)
    {
        Vector128<uint> overV = Vector128.GreaterThanOrEqual(rawIndexV, textureHeightV);
        return rawIndexV - (overV & textureHeightV);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint RenderWallColumn2(
        uint width,
        uint x,
        int textureHeight,
        uint startY,
        uint endY,
        uint textureYPos_u,
        uint textureYIncr_u,
        uint* screenPtr,
        uint* textureBuffer
        )
    {
        Debug.Assert(endY >= startY);
        uint* screenIndexPtr = screenPtr + startY * width + x;
        uint* screenIndexPtrEnd = screenPtr + endY * width + x;

        while (screenIndexPtr != screenIndexPtrEnd)
        {
            uint texelIndex = WrapTextureIndex(textureYPos_u >> 16, textureHeight);
            uint pixel = *(textureBuffer + texelIndex);

            T.Draw(screenIndexPtr, pixel);

            screenIndexPtr += width;
            textureYPos_u += textureYIncr_u;
        }

        return textureYPos_u;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void RenderWallColumn(
        uint width,
        uint x,
        int textureHeight,
        uint startY,
        uint endY,
        uint textureYPos_u,
        uint textureYIncr_u,
        uint* screenPtr,
        uint* textureBuffer
        )
    {
        Debug.Assert(endY >= startY);
        uint* screenIndexPtr = screenPtr + startY * width + x;
        uint* screenIndexPtrEnd = screenPtr + endY * width + x;

        while (screenIndexPtr < screenIndexPtrEnd)
        {
            uint texelIndex = WrapTextureIndex(textureYPos_u >> 16, textureHeight);
            uint pixel = *(textureBuffer + texelIndex);

            T.Draw(screenIndexPtr, pixel);

            screenIndexPtr += width;
            textureYPos_u += textureYIncr_u;
        }
    }
}
