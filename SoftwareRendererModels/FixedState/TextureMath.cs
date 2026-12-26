namespace SoftwareRendererModels.FixedState;

// AI Assisted
internal static class TextureMath
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int EnsureOffsetIsPositive(int length, int offset)
    {
        offset %= length;

        if (offset < 0)
        {
            offset = length + offset;
        }

        return offset;
    }
}
