using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// what is still open of each screen column. Lives across portal depths.
/// AI Assisted
/// </summary>
internal readonly unsafe struct ColumnWindow
{
    public readonly RenderColumnStatus* StatusPtr;
    public readonly int* CeilingStartPtr;  // first open row
    public readonly int* FloorEndPtr;  // row after the last open one
    private readonly int _width;

    public ColumnWindow(RenderColumnStatus* statusPtr, int* ceilingStartPtr, int* floorEndPtr, int width)
    {
        StatusPtr = statusPtr;
        CeilingStartPtr = ceilingStartPtr;
        FloorEndPtr = floorEndPtr;
        _width = width;
    }

    public Span<RenderColumnStatus> Status => new(StatusPtr, _width);
    public Span<int> CeilingStart => new(CeilingStartPtr, _width);
    public Span<int> FloorEnd => new(FloorEndPtr, _width);
}
