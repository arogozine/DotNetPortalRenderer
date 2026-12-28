using System.Numerics;
using Tooling;

namespace RenderingEngine.Rendering.Pixels;

/// <summary>
/// Where the pixels of a plane find their texels.
/// AI Assisted
/// </summary>
internal interface IPlaneTexels<TMapping>
    where TMapping : struct
{
    /// <summary>
    /// the texel index of a pixel per lane, from the row distance and the column's x multiplier. Static, so a generic
    /// caller does not copy the mapping.
    /// </summary>
    static abstract Vector<int> Texel(in TMapping mapping, Vector<float> rowDistance, Vector<float> columnMultiplier);
}

/// <summary>
/// The rows a plane covers, per column. All pointers are indexed from <see cref="FromX"/>.
/// AI Assisted
/// </summary>
internal readonly unsafe struct PlaneSpans(ushort* runsPtr, int* topPtr, int* bottomPtr, int fromX, int toX)
{
    /// <summary>how many of the following columns are drawn, per column</summary>
    public readonly ushort* RunsPtr = runsPtr;
    public readonly int* TopPtr = topPtr;
    public readonly int* BottomPtr = bottomPtr;
    public readonly int FromX = fromX;
    public readonly int ToX = toX;
}

/// <summary>
/// Draws planes seen at an angle: floors, ceilings and floor sprites.
/// Columns that share rows are drawn a group at a time along the rows, the others one by one.
/// AI Assisted
/// </summary>
/// <typeparam name="TPixel">How each pixel, or pixel line, is drawn</typeparam>
/// <typeparam name="TTexels">How a pixel finds its texel, compiled for what the mapping does</typeparam>
/// <typeparam name="TMapping">What the texels are found from</typeparam>
internal static unsafe class PlaneRasterizer<TPixel, TTexels, TMapping>
    where TPixel : IDrawPixel
    where TTexels : IPlaneTexels<TMapping>
    where TMapping : struct
{
    public static void Draw(in TMapping mapping, in PlaneSpans spans, float* rowDistances, uint* texturePtr, uint* screenPtr, int width)
    {
        Vector<int> widthDiv2V = Vector.Create(width >> 1) - Vector.CreateSequence(0, 1);
        Vector<float> xPosIncrV = Vector.Create(1f / (width * -EngineConstants.HeightToWidthRatio));

        ushort* repeatedCount = spans.RunsPtr;
        int fromX = spans.FromX;

        for (int x = fromX; x <= spans.ToX;)
        {
            ushort count = repeatedCount[x - fromX];

            if (count == 0)
            {
                x++;
                continue;
            }

            // Attempt horizontal rendering
            if (count >= Vector<int>.Count)
            {
                Vector<int> fromV = Vector.Load(spans.TopPtr + (x - fromX));
                Vector<int> toV = Vector.Load(spans.BottomPtr + (x - fromX));

                (int min_t, int max_t, int min_b, int max_b) = LaneRows.CalculateTopBottoms(fromV, toV);

                if (min_b > max_t)
                {
                    Vector<float> columnMultiplierV = Vector.ConvertToSingle(widthDiv2V - Vector.Create(x)) * xPosIncrV;

                    DrawGroup(in mapping, rowDistances, texturePtr, screenPtr + x, width,
                        min_t, max_t, min_b, max_b, fromV, toV, columnMultiplierV);

                    x += Vector<int>.Count;
                    continue;
                }
            }

            // one group at most, as the columns after it may share rows again
            int columns = Math.Min((int)count, Vector<int>.Count);

            DrawColumns(in mapping, in spans, rowDistances, texturePtr, screenPtr, width, x, columns);
            x += columns;
        }
    }

    // the methods below that are not inlined are split so that each inlines the mapping at most once: inlining it more
    // uses up the method's inlining budget, which leaves calls to vector operations behind
    // their row loops read a local copy of the mapping: through the reference, every row loads its vectors from memory again.
    // Only the fields the texels use are copied. Passing the local on by reference would keep it in memory.

    /// <summary>a group of columns that shares rows</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawGroup(in TMapping mapping, float* rowDistances, uint* texturePtr, uint* screenPtr, int width,
        int min_t, int max_t, int min_b, int max_b, Vector<int> fromV, Vector<int> toV, Vector<float> columnMultiplierV)
    {
        // render tops where there is no shared window
        if (min_t != max_t)
        {
            DrawTops(in mapping, rowDistances, texturePtr, screenPtr + min_t * width, width,
                min_t, max_t, fromV, columnMultiplierV);
        }

        uint* linePtr = screenPtr + max_t * width;
        TMapping local = mapping;

        for (int y = max_t; y < min_b; y++, linePtr += width)
        {
            Vector<int> textureIndex = TTexels.Texel(in local, Vector.Create(*(rowDistances + y)), columnMultiplierV);
            TPixel.DrawLine(linePtr, Vector.Gather(texturePtr, textureIndex));
        }

        // render bottoms where there is no shared window
        if (min_b != max_b)
        {
            DrawBottoms(in mapping, rowDistances, texturePtr, screenPtr + min_b * width, width,
                min_b, max_b, toV, columnMultiplierV);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawTops(in TMapping mapping, float* rowDistances, uint* texturePtr, uint* screenPtr, int width,
        int min_t, int max_t, Vector<int> fromV, Vector<float> columnMultiplierV)
    {
        TMapping local = mapping;

        for (int y = min_t; y < max_t; y++, screenPtr += width)
        {
            Vector<uint> maskV = Vector.LessThanOrEqual(fromV, Vector.Create(y)).As<int, uint>();
            Vector<int> textureIndexV = TTexels.Texel(in local, Vector.Create(*(rowDistances + y)), columnMultiplierV);
            DrawMasked(screenPtr, texturePtr, textureIndexV, maskV);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawBottoms(in TMapping mapping, float* rowDistances, uint* texturePtr, uint* screenPtr, int width,
        int min_b, int max_b, Vector<int> toV, Vector<float> columnMultiplierV)
    {
        TMapping local = mapping;

        for (int y = min_b; y < max_b; y++, screenPtr += width)
        {
            Vector<uint> maskV = Vector.GreaterThan(toV, Vector.Create(y)).As<int, uint>();
            Vector<int> textureIndexV = TTexels.Texel(in local, Vector.Create(*(rowDistances + y)), columnMultiplierV);
            DrawMasked(screenPtr, texturePtr, textureIndexV, maskV);
        }
    }

    /// <summary>a run of columns drawn one by one, with one call for the run</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DrawColumns(in TMapping mapping, in PlaneSpans spans, float* rowDistances, uint* texturePtr,
        uint* screenPtr, int width, int x, int count)
    {
        int widthDiv2 = width >> 1;
        float xPosIncr = 1f / (width * -EngineConstants.HeightToWidthRatio);
        int* topPtr = spans.TopPtr - spans.FromX;
        int* bottomPtr = spans.BottomPtr - spans.FromX;

        for (int end = x + count; x < end; x++)
        {
            DrawColumn(in mapping, rowDistances, texturePtr, screenPtr, width,
                topPtr[x], bottomPtr[x], x, (widthDiv2 - x) * xPosIncr);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void DrawMasked(uint* screenPtr, uint* texturePtr, Vector<int> textureIndexV, Vector<uint> maskV)
    {
        TPixel.DrawLine(screenPtr, Vector.GatherMask(texturePtr, textureIndexV, maskV), maskV);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void DrawColumn(in TMapping mapping, float* rowDistances, uint* texturePtr, uint* screenPtr, int width,
        int fromY, int toY, int x, float columnMultiplier)
    {
        int rem = (toY - fromY) & (Vector<int>.Count - 1);
        toY -= rem;

        Vector<float> incrementVector = Vector.Load(rowDistances + fromY);
        Vector<float> columnMultiplierV = Vector.Create(columnMultiplier);

        uint* screenTex = screenPtr + fromY * width + x;
        uint* toScalePtr = screenPtr + toY * width + x;
        nint stride = width;

        while (screenTex != toScalePtr)
        {
            Vector<int> textureIndex = TTexels.Texel(in mapping, incrementVector, columnMultiplierV);
            Vector<uint> gathered = Vector.Gather(texturePtr, textureIndex);
            // indexing the vector checks the range and copies it to the stack again for every pixel
            ref uint texelRef = ref Unsafe.As<Vector<uint>, uint>(ref gathered);

            // four at a time: with one per step the counter is spilled, which costs more than the pixel
            for (int i = 0; i < Vector<int>.Count; i += 4, screenTex += stride * 4)
            {
                TPixel.Draw(screenTex, Unsafe.Add(ref texelRef, i));
                TPixel.Draw(screenTex + stride, Unsafe.Add(ref texelRef, i + 1));
                TPixel.Draw(screenTex + stride * 2, Unsafe.Add(ref texelRef, i + 2));
                TPixel.Draw(screenTex + stride * 3, Unsafe.Add(ref texelRef, i + 3));
            }

            fromY += Vector<float>.Count;
            incrementVector = Vector.Load(rowDistances + fromY);
        }

        if (rem <= 0)
        {
            return;
        }

        // its own local: taking the address of the one above would store it on every pass of that loop
        Vector<int> tailIndex = TTexels.Texel(in mapping, incrementVector, columnMultiplierV);

        ref int indexRef = ref Unsafe.As<Vector<int>, int>(ref tailIndex);

        for (int i = 0; i < rem; i++, screenTex += width)
        {
            TPixel.Draw(screenTex, *(texturePtr + Unsafe.Add(ref indexRef, i)));
        }
    }
}
