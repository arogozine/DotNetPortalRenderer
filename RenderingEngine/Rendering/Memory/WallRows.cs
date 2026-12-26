namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// the rows of the wall in each screen column. A column holds the wall that claimed it at the current depth.
/// AI Assisted
/// </summary>
internal readonly unsafe struct WallRows
{
    public readonly int* TopPtr;  // within the column window
    public readonly int* BottomPtr;
    public readonly int* PortalTopPtr;  // the opening of a portal wall, within the wall
    public readonly int* PortalBottomPtr;
    public readonly int* OpeningBottomPtr;  // the bottom of the opening before clamping, which anchors the lower texture
    private readonly int _width;

    public WallRows(int* topPtr, int* bottomPtr, int* portalTopPtr, int* portalBottomPtr, int* openingBottomPtr, int width)
    {
        TopPtr = topPtr;
        BottomPtr = bottomPtr;
        PortalTopPtr = portalTopPtr;
        PortalBottomPtr = portalBottomPtr;
        OpeningBottomPtr = openingBottomPtr;
        _width = width;
    }

    public Span<int> Top => new(TopPtr, _width);
    public Span<int> Bottom => new(BottomPtr, _width);
    public Span<int> PortalTop => new(PortalTopPtr, _width);
    public Span<int> PortalBottom => new(PortalBottomPtr, _width);
    public Span<int> OpeningBottom => new(OpeningBottomPtr, _width);
}
