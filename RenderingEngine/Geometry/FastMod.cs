namespace RenderingEngine.Geometry;

/// <summary>
/// The remainder by a divisor that stays the same over many values, with two multiplications instead of a division
/// (Lemire's method). The result has the sign of the value, like <c>%</c>.
/// AI Assisted
/// </summary>
internal readonly struct FastMod
{
    private readonly ulong _multiplier;
    private readonly uint _divisor;

    public FastMod(int divisor)
    {
        Debug.Assert(divisor > 0);

        _divisor = (uint)divisor;
        _multiplier = unchecked((ulong.MaxValue / _divisor) + 1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Remainder(int value)
    {
        int sign = value >> 31;
        uint magnitude = (uint)((value ^ sign) - sign);
        int remainder = (int)Math.BigMul(_multiplier * magnitude, _divisor, out ulong _);

        return (remainder ^ sign) - sign;
    }
}
