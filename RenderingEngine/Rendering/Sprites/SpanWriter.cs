using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Fills the spans of one sprite or transparent wall, a column at a time.
/// Every column of the range is either set or skipped before finishing.
/// AI Assisted
/// </summary>
internal readonly unsafe ref struct SpanWriter
{
    private const ushort Drawn = 1;  // marks a drawn column, until finishing turns the marks into runs

    // indexed by screen column. Plain fields, as a nested TexelColumns makes the JIT spill more in the column loops
    private readonly int* _topPtr;
    private readonly int* _bottomPtr;
    private readonly uint* _texelXPtr;
    private readonly uint* _texelYPtr;
    private readonly uint* _texelYStepPtr;
    private readonly ushort* _runsPtr;
    private readonly int _fromX;
    private readonly int _toX;

    /// <param name="runsPtr">the first one for <paramref name="fromX"/></param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SpanWriter(in TexelColumns texels, ushort* runsPtr, int fromX, int toX)
    {
        _topPtr = texels.SpanTopPtr;
        _bottomPtr = texels.SpanBottomPtr;
        _texelXPtr = (uint*)texels.TexelXPtr;
        _texelYPtr = (uint*)texels.TexelYPtr;
        _texelYStepPtr = (uint*)texels.TexelYStepPtr;
        _runsPtr = runsPtr - fromX;
        _fromX = fromX;
        _toX = toX;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Skip(int x) => _runsPtr[x] = 0;

    /// <summary>the rows of a column, for spans drawn without texel columns</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(int x, int top, int bottom)
    {
        _topPtr[x] = top;
        _bottomPtr[x] = bottom;
        _runsPtr[x] = Drawn;
    }

    /// <param name="texelY">16.16, at the top row</param>
    /// <param name="texelYStep">16.16, per row</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(int x, int top, int bottom, uint texelX, uint texelY, uint texelYStep)
    {
        Set(x, top, bottom);

        _texelXPtr[x] = texelX;
        _texelYPtr[x] = texelY;
        _texelYStepPtr[x] = texelYStep;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TexturedSpans Finish() =>
        new((uint*)_topPtr, (uint*)_bottomPtr, _texelXPtr, _texelYPtr, _texelYStepPtr, BuildRuns(), _fromX, _toX);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PlaneSpans FinishPlane() =>
        new(BuildRuns(), _topPtr + _fromX, _bottomPtr + _fromX, _fromX, _toX);

    // returns the run of the first column
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ushort* BuildRuns()
    {
        ushort* runsPtr = _runsPtr + _fromX;
        _ = RepeatedValues.PopulateRepeatedValuesInPlace(runsPtr, _toX - _fromX + 1);

        return runsPtr;
    }
}
