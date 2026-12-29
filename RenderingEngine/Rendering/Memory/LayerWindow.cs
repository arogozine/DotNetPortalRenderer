namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// The open rows of each screen column in one slot of the window cache.
/// AI Assisted
/// </summary>
internal readonly ref struct LayerWindow(Span<int> top, Span<int> bottom)
{
    public readonly Span<int> Top = top;
    public readonly Span<int> Bottom = bottom;
}
