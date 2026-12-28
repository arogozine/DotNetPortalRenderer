namespace Benchmark.Benchmarks;

public enum RowShape
{
    /// <summary>every column covers the same rows</summary>
    Level,
    /// <summary>tops and bottoms differ, and every group of columns shares rows</summary>
    Uneven,
    /// <summary>level, except for one group near the left that shares no row, so the rest of the run is drawn column by column</summary>
    SplitGroup
}

// AI Assisted
// the rows each screen column covers, in the lower half of a 400 row screen
internal static class RowShapes
{
    private const int SplitFrom = 16;
    private const int SplitColumns = 32;

    public static (int Top, int Bottom) Of(RowShape shape, int x) => shape switch
    {
        RowShape.Uneven => (210 + (x * 7 % 23), 390 - (x * 5 % 19)),
        RowShape.SplitGroup when x >= SplitFrom && x < SplitFrom + SplitColumns => (x & 1) == 0 ? (210, 280) : (320, 390),
        _ => (210, 390)
    };
}
