namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// one textured draw: what a core renderer reads for each column
/// AI Assisted
/// </summary>
internal readonly unsafe struct TexturedSpans
{
    // indexed by screen column
    public readonly uint* TopPtr;
    public readonly uint* BottomPtr;
    public readonly uint* TexelXPtr;
    public readonly uint* TexelYPtr;
    public readonly uint* TexelYStepPtr;

    public readonly ushort* RunsPtr;  // repeat counts, the first one for FromX
    public readonly int FromX;
    public readonly int ToX;  // inclusive

    public TexturedSpans(uint* topPtr, uint* bottomPtr, uint* texelXPtr, uint* texelYPtr, uint* texelYStepPtr,
        ushort* runsPtr, int fromX, int toX)
    {
        TopPtr = topPtr;
        BottomPtr = bottomPtr;
        TexelXPtr = texelXPtr;
        TexelYPtr = texelYPtr;
        TexelYStepPtr = texelYStepPtr;
        RunsPtr = runsPtr;
        FromX = fromX;
        ToX = toX;
    }
}
