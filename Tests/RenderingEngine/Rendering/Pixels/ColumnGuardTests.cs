using System.Numerics;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Flats;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Skybox;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Snapshot;
using Tooling;

namespace Tests.RenderingEngine.Rendering.Pixels;

/// <summary>
/// Drawing a range of columns must leave the columns next to it alone, as another thread may be drawing them.
/// Writing back the value that was there passes these tests, so the writers have to be read for that too.
/// AI Assisted
/// </summary>
public unsafe class ColumnGuardTests
{
    private const int Width = 96;
    private const int Height = 64;
    private const int TextureSize = 64;
    private const uint Guard = 0xDEADBEEF;

    public enum Edges { Level, Staggered, Disjoint }

    public enum Pixel { Simple, Transparent, Alpha }

    public static TheoryData<Edges, Pixel> Cases()
    {
        var cases = new TheoryData<Edges, Pixel>();

        foreach (Edges edges in Enum.GetValues<Edges>())
        {
            foreach (Pixel pixel in Enum.GetValues<Pixel>())
            {
                cases.Add(edges, pixel);
            }
        }

        return cases;
    }

    // ranges narrower and wider than a vector, starting on and off a multiple of its width
    private static IEnumerable<(int From, int To)> Ranges()
    {
        foreach (int from in new[] { 16, 17, 23 })
        {
            foreach (int length in new[] { 1, 3, 4, 5, 7, 8, 9, 15, 16, 17, 31, 33 })
            {
                yield return (from, from + length - 1);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Columns_StayInTheirRange(Edges edges, Pixel pixel)
    {
        // 64 wraps by a mask, 48 by a modulo or by a single subtraction
        foreach ((int textureHeight, bool tiled) in new[] { (64, true), (48, true), (48, false) })
        {
            AssertStaysInRange(edges, (uint* screen, in TexturedSpans spans, uint* texture) =>
            {
                switch (pixel)
                {
                    case Pixel.Simple:
                        SpanDrawer.DrawColumns<DrawSimplePixel>(in spans, texture, screen, Width, textureHeight, tiled);
                        break;
                    case Pixel.Transparent:
                        SpanDrawer.DrawColumns<DrawTransparentPixel>(in spans, texture, screen, Width, textureHeight, tiled);
                        break;
                    default:
                        SpanDrawer.DrawColumns<DrawAlphaPixel>(in spans, texture, screen, Width, textureHeight, tiled);
                        break;
                }
            });
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void SpriteRows_StayInTheirRange(Edges edges, Pixel pixel)
    {
        AssertStaysInRange(edges, (uint* screen, in TexturedSpans spans, uint* texture) =>
        {
            switch (pixel)
            {
                case Pixel.Simple:
                    SpanDrawer.DrawRows<DrawSimplePixel>(in spans, texture, screen, Width);
                    break;
                case Pixel.Transparent:
                    SpanDrawer.DrawRows<DrawTransparentPixel>(in spans, texture, screen, Width);
                    break;
                default:
                    SpanDrawer.DrawRows<DrawAlphaPixel>(in spans, texture, screen, Width);
                    break;
            }
        });
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Planes_StayInTheirRange(Edges edges, Pixel pixel)
    {
        float[] rowDistances = new float[Height + Vector<float>.Count];

        for (int y = 0; y < rowDistances.Length; y++)
        {
            rowDistances[y] = Height / (float)(y == Height / 2 ? 1 : Height / 2 - y);
        }

        AssertStaysInRange(edges, (uint* screen, in TexturedSpans spans, uint* texture) =>
        {
            var eye = new Eye { Sin = 0.6f, Cos = 0.8f, X = 12f, Y = 34f, Z = 41f };
            var mapping = new FlatMapping(in eye, 41f, 0f, 0f, TextureSize, TextureSize - 1, TextureSize - 1, XyOpts.None, null);
            var plane = new PlaneSpans(spans.RunsPtr, (int*)spans.TopPtr + spans.FromX, (int*)spans.BottomPtr + spans.FromX,
                spans.FromX, spans.ToX);

            fixed (float* rows = rowDistances)
            {
                switch (pixel)
                {
                    case Pixel.Simple:
                        mapping.Draw<DrawSimplePixel>(in plane, rows, texture, screen, Width);
                        break;
                    case Pixel.Transparent:
                        mapping.Draw<DrawTransparentPixel>(in plane, rows, texture, screen, Width);
                        break;
                    default:
                        mapping.Draw<DrawAlphaPixel>(in plane, rows, texture, screen, Width);
                        break;
                }
            }
        });
    }

    [Theory]
    [InlineData(Edges.Level)]
    [InlineData(Edges.Staggered)]
    [InlineData(Edges.Disjoint)]
    public void Sky_StaysInItsRange(Edges edges)
    {
        float[] angles = new float[Width];
        int[] ceilingStart = new int[Width];
        int[] floorEnd = Enumerable.Repeat(Height, Width).ToArray();

        for (int x = 0; x < Width; x++)
        {
            angles[x] = MathF.Atan(-1f + 2f * x / Width);
        }

        // a width that is a power of two, and one that is not
        foreach (int textureWidth in new[] { 64, 48 })
        {
            AssertStaysInRange(edges, (uint* screen, in TexturedSpans spans, uint* texture) =>
            {
                fixed (float* anglesPtr = angles)
                fixed (int* ceilingStartPtr = ceilingStart)
                fixed (int* floorEndPtr = floorEnd)
                {
                    if (textureWidth == 64)
                    {
                        SkyboxPass.RenderSkybox<PowerOfTwoWrap>(0.1f, 4, spans.RunsPtr, anglesPtr, screen, texture, spans.FromX,
                            spans.ToX, (int*)spans.TopPtr, (int*)spans.BottomPtr, ceilingStartPtr, floorEndPtr, Width, textureWidth, 1f);
                    }
                    else
                    {
                        SkyboxPass.RenderSkybox<ModuloWrap>(0.1f, 4, spans.RunsPtr, anglesPtr, screen, texture, spans.FromX,
                            spans.ToX, (int*)spans.TopPtr, (int*)spans.BottomPtr, ceilingStartPtr, floorEndPtr, Width, textureWidth, 1f);
                    }
                }
            });
        }
    }

    private delegate void Draw(uint* screen, in TexturedSpans spans, uint* texture);

    private static void AssertStaysInRange(Edges edges, Draw draw)
    {
        foreach ((int from, int to) in Ranges())
        {
            uint[] screen = Enumerable.Repeat(Guard, Width * Height).ToArray();
            uint[] texture = new uint[TextureSize * TextureSize];
            ushort[] runs = new ushort[to - from + 1];

            for (int i = 0; i < texture.Length; i++)
            {
                // some texels are see-through, so that the masked paths leave gaps
                texture[i] = i % 7 == 0 ? 0u : 0xFF000000u | (uint)i;
            }

            // the writers load these aligned when the first column of a group is on a multiple of the vector width
            using AlignedMemoryPool columns = AlignedMemoryPool.GeneratePool(Width, 5);
            uint* top = columns.GetBucketPtr<uint>(0);
            uint* bottom = columns.GetBucketPtr<uint>(1);
            uint* texelX = columns.GetBucketPtr<uint>(2);
            uint* texelY = columns.GetBucketPtr<uint>(3);
            uint* texelYStep = columns.GetBucketPtr<uint>(4);

            for (int x = 0; x < Width; x++)
            {
                (top[x], bottom[x]) = edges switch
                {
                    Edges.Level => (8u, 56u),
                    Edges.Staggered => ((uint)(8 + x % 5), (uint)(56 - x % 7)),
                    _ => ((uint)(2 + x % 4 * 15), (uint)(12 + x % 4 * 15))
                };
                texelX[x] = (uint)(x % 16 * 48);
                texelY[x] = 0;
                texelYStep[x] = 1u << 16;
            }

            Array.Fill(runs, (ushort)runs.Length);
            _ = RepeatedValues.PopulateRepeatedValuesInPlace(runs.AsSpan());

            fixed (uint* screenPtr = screen)
            fixed (uint* texturePtr = texture)
            fixed (ushort* runsPtr = runs)
            {
                var spans = new TexturedSpans(top, bottom, texelX, texelY, texelYStep, runsPtr, from, to);
                draw(screenPtr, in spans, texturePtr);
            }

            bool drawn = false;

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (x >= from && x <= to)
                    {
                        drawn |= screen[y * Width + x] != Guard;
                    }
                    else
                    {
                        Assert.True(screen[y * Width + x] == Guard, $"column {x} of row {y} was written when drawing {from} to {to}");
                    }
                }
            }

            Assert.True(drawn, $"nothing was drawn from {from} to {to}");
        }
    }
}
