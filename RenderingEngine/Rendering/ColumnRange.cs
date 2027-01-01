namespace RenderingEngine.Rendering;

/// <summary>
/// The screen columns from <paramref name="From"/> up to, not including, <paramref name="To"/>.
/// AI Assisted
/// </summary>
internal readonly record struct ColumnRange(int From, int To)
{
    public bool Contains(int x) => x >= From && x < To;
}
