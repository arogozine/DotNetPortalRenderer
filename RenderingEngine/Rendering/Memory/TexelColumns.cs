namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// where each screen column samples its texture, filled before the column is drawn.
/// Sprites and transparent walls also keep the rows they cover here, as walls have theirs in <see cref="WallRows"/>.
/// AI Assisted
/// </summary>
internal readonly unsafe struct TexelColumns
{
    public readonly int* TexelXPtr;
    public readonly int* TexelYPtr;  // 16.16, at the top row
    public readonly int* TexelYStepPtr;  // 16.16, per row
    public readonly int* SpanTopPtr;
    public readonly int* SpanBottomPtr;

    public TexelColumns(int* texelXPtr, int* texelYPtr, int* texelYStepPtr, int* spanTopPtr, int* spanBottomPtr)
    {
        TexelXPtr = texelXPtr;
        TexelYPtr = texelYPtr;
        TexelYStepPtr = texelYStepPtr;
        SpanTopPtr = spanTopPtr;
        SpanBottomPtr = spanBottomPtr;
    }

    /// <summary>the columns <paramref name="fromX"/> to <paramref name="toX"/>, covering the given rows</summary>
    public TexturedSpans Spans(int* topPtr, int* bottomPtr, ushort* runsPtr, int fromX, int toX) =>
        new((uint*)topPtr, (uint*)bottomPtr, (uint*)TexelXPtr, (uint*)TexelYPtr, (uint*)TexelYStepPtr, runsPtr, fromX, toX);
}
