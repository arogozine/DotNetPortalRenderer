namespace RenderingEngine.Rendering.Pixels;

internal static class LaneAlignment
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsAligned(int x, int laneCount) => 0 == (x & (laneCount - 1));
}
