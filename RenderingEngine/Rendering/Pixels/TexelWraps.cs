using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Tooling;

namespace RenderingEngine.Rendering.Pixels;

/// <summary>
/// How a texel coordinate that runs past the texture wraps. <c>prepared</c> is the result of <see cref="Prepare"/>,
/// passed to the vector forms both broadcast and as a scalar.
/// AI Assisted
/// </summary>
internal interface ITexelWrap
{
    static abstract uint Prepare(int size);

    static abstract uint Wrap(uint texel, uint prepared);

    static abstract Vector256<uint> Wrap(Vector256<uint> texels, Vector256<uint> preparedV, uint prepared);

    static abstract Vector128<uint> Wrap(Vector128<uint> texels, Vector128<uint> preparedV, uint prepared);

    static abstract Vector<int> Wrap(Vector<int> texels, Vector<int> preparedV, uint prepared);

    /// <summary>
    /// whether rows that not every column covers are drawn lane by lane, rather than gathered and then masked
    /// </summary>
    static virtual bool DrawsMaskedRowsByLane => false;
}

/// <summary>
/// For sizes that are a power of 2.
/// AI Assisted
/// </summary>
internal readonly struct PowerOfTwoWrap : ITexelWrap
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Prepare(int size) => (uint)(size - 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Wrap(uint texel, uint prepared) => texel & prepared;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<uint> Wrap(Vector256<uint> texels, Vector256<uint> preparedV, uint prepared) => texels & preparedV;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector128<uint> Wrap(Vector128<uint> texels, Vector128<uint> preparedV, uint prepared) => texels & preparedV;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<int> Wrap(Vector<int> texels, Vector<int> preparedV, uint prepared) => texels & preparedV;
}

/// <summary>
/// Subtracts the size once, for textures that do not repeat. It is not a modulo.
/// AI Assisted
/// </summary>
internal readonly struct SingleWrap : ITexelWrap
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Prepare(int size) => (uint)size;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Wrap(uint texel, uint prepared) => texel >= prepared ? texel - prepared : texel;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<uint> Wrap(Vector256<uint> texels, Vector256<uint> preparedV, uint prepared) =>
        texels - (Vector256.GreaterThanOrEqual(texels, preparedV) & preparedV);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector128<uint> Wrap(Vector128<uint> texels, Vector128<uint> preparedV, uint prepared) =>
        texels - (Vector128.GreaterThanOrEqual(texels, preparedV) & preparedV);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<int> Wrap(Vector<int> texels, Vector<int> preparedV, uint prepared) =>
        texels - (Vector.GreaterThanOrEqual(texels.As<int, uint>(), preparedV.As<int, uint>()).As<uint, int>() & preparedV);
}

/// <summary>
/// For any size. Texels must fit a signed int, which the faster signed vector <c>%</c> needs.
/// AI Assisted
/// </summary>
internal readonly struct ModuloWrap : ITexelWrap
{
    // without AVX2 the gather is done in software, and drawing lane by lane is faster with this wrap
    public static bool DrawsMaskedRowsByLane
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => !Avx2.IsSupported;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Prepare(int size) => (uint)size;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Wrap(uint texel, uint prepared) => texel % prepared;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector256<uint> Wrap(Vector256<uint> texels, Vector256<uint> preparedV, uint prepared) =>
        (texels.AsInt32() % (int)prepared).AsUInt32();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector128<uint> Wrap(Vector128<uint> texels, Vector128<uint> preparedV, uint prepared) =>
        (texels.AsInt32() % (int)prepared).AsUInt32();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<int> Wrap(Vector<int> texels, Vector<int> preparedV, uint prepared)
    {
        if (Vector<int>.Count == Vector256<int>.Count)
        {
            return (texels.AsVector256() % (int)prepared).AsVector();
        }

        if (Vector<int>.Count == Vector128<int>.Count)
        {
            return (texels.AsVector128() % (int)prepared).AsVector();
        }

        for (int i = 0; i < Vector<int>.Count; i++)
        {
            texels = texels.WithElement(i, texels[i] % (int)prepared);
        }

        return texels;
    }
}
