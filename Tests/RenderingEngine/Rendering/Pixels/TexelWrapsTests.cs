using System.Numerics;
using RenderingEngine.Rendering.Pixels;

namespace Tests.RenderingEngine.Rendering.Pixels;

/// <summary>
/// AI Assisted
/// </summary>
public class TexelWrapsTests
{
    [Fact]
    public void Wrap_OfAVector_MatchesTheScalarWrapForPowerOfTwoSizes() => AssertLanesMatch<PowerOfTwoWrap>(256);

    [Fact]
    public void Wrap_OfAVector_MatchesTheScalarWrapForSingleWrap() => AssertLanesMatch<SingleWrap>(200);

    [Fact]
    public void Wrap_OfAVector_MatchesTheScalarWrapForAnySize() => AssertLanesMatch<ModuloWrap>(200);

    private static void AssertLanesMatch<TWrap>(int size) where TWrap : struct, ITexelWrap
    {
        uint prepared = TWrap.Prepare(size);
        Vector<int> preparedV = Vector.Create((int)prepared);

        for (int from = 0; from < size * 4; from += Vector<int>.Count)
        {
            Vector<int> texels = Vector.CreateSequence(from, 1);
            Vector<int> wrapped = TWrap.Wrap(texels, preparedV, prepared);

            for (int i = 0; i < Vector<int>.Count; i++)
            {
                Assert.Equal((int)TWrap.Wrap((uint)texels[i], prepared), wrapped[i]);
            }
        }
    }
}
