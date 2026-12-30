using System.Numerics;
using Tooling;

namespace RenderingEngine.Rendering.Pixels;

/// <summary>
/// Draws sprites along the rows, for columns that share their rows and texel step.
/// AI Assisted
/// </summary>
/// <typeparam name="TPixel">How each pixel, or pixel line, is drawn</typeparam>
internal static unsafe class RowSpriteRasterizer<TPixel>
    where TPixel : IDrawPixel
{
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
        // inlined into the sprite pass, the JIT sometimes keeps the texture positions on the stack
        [MethodImpl(MethodImplOptions.NoInlining)]
        void RenderStrip(uint i)
        {
            Vector<uint> startYV = I.Load(startY + i);
            Vector<uint> endYV = I.Load(endY + i);
            Vector<uint> texturePosV = I.Load(texturePos + i);
            Vector<uint> textureYIncrV = I.Load(textureYIncr_u + i);
            Vector<uint> textureYPosV = I.Load(textureYPos_u + i);

            (int min_t, int max_t, int min_b, int max_b) = LaneRows.CalculateTopBottoms(startYV.As<uint, int>(), endYV.As<uint, int>());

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
                    TPixel.DrawLine(screenIndexPtr, Vector.Gather(textureBuffer, texelIndexV.As<uint, int>()));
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

                TPixel.DrawLine(screenIndexPtr, Vector.GatherMask(textureBuffer, texelIndexV.As<uint, int>(), maskV), maskV);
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
                TPixel.Draw(screenIndexPtr, textureColumnPtr[textureYPos >> 16]);
                textureYPos += textureYIncr;
            }

            textureYPos_u[i] = textureYPos;
        }
    }
}
