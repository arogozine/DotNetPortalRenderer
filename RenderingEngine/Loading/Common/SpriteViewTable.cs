namespace RenderingEngine.Loading.Common;

// AI Assisted
/// <summary>
/// the CON <c>action</c> view types. Each view type lays its angles out clockwise from the front,
/// naming the art tile (1-based, relative to the frame) shown at every angle and whether that tile is mirrored.
/// </summary>
internal static class SpriteViewTable
{
    private static ReadOnlySpan<byte> Type2 => [1, 2, 1, 2, 1, 2, 1, 2];
    private static ReadOnlySpan<byte> Type3And4 => [1, 2, 3, 4, 4, 3, 2, 1, 1, 2, 3, 4, 4, 3, 2, 1];
    private static ReadOnlySpan<byte> Type5 => [1, 2, 3, 4, 5, 4, 3, 2];
    private static ReadOnlySpan<byte> Type7 => [1, 2, 3, 4, 5, 6, 7, 6, 5, 4, 3, 2];
    private static ReadOnlySpan<byte> Type8 => [1, 2, 3, 4, 5, 6, 7, 8];
    private static ReadOnlySpan<byte> Type9 => [1, 2, 3, 4, 5, 6, 7, 8, 9, 8, 7, 6, 5, 4, 3, 2];
    private static ReadOnlySpan<byte> Type12 => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
    private static ReadOnlySpan<byte> Type16 => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];

    /// <summary>The tile shown at each angle, or empty when the view type draws the same tile from every angle.</summary>
    public static ReadOnlySpan<byte> GetTiles(int viewType)
    {
        return viewType switch
        {
            2 => Type2,
            3 or 4 => Type3And4,
            5 => Type5,
            7 => Type7,
            8 => Type8,
            9 => Type9,
            12 => Type12,
            16 => Type16,
            _ => default
        };
    }

    public static bool IsMirrored(int viewType, int angleIndex)
    {
        return viewType switch
        {
            3 or 4 => (angleIndex & 7) > 3,
            5 => angleIndex > 4,
            7 => angleIndex > 6,
            9 => angleIndex > 8,
            _ => false
        };
    }
}
