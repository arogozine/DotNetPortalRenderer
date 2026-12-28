using System.Numerics;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Flats;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Snapshot;

namespace Tests.RenderingEngine.Rendering.Flats;

/// <summary>
/// Every combination of slope, mirror and rotation is drawn by its own compiled mapping.
/// AI Assisted
/// </summary>
public unsafe class FlatMappingTests
{
    private const int Width = 480;
    private const int Height = 200;
    private const int TextureSize = 64;
    private const int FromY = 120;
    private const int ToY = 181;

    private static readonly (Vector3 Point, Vector3 Normal, float Height) Slope = (new(3f, 5f, 10f), new(0.1f, 0.2f, 1f), 0f);

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void Draw_AppliesWhatTheMappingDoes(bool sloped, bool mirrored, bool rotated)
    {
        Matrix3x2? sameMirror = mirrored ? Matrix3x2.Identity : null;
        (float, float, Vector2, float)? sameRotation = rotated ? (0f, 1f, Vector2.Zero, 1f) : null;

        uint[] identity = Render(sloped, sameMirror, sameRotation);

        // a transform that changes nothing leaves the pixels as they are without it
        Assert.Equal(Render(sloped, null, null), identity);

        if (sloped)
        {
            Assert.NotEqual(Render(false, sameMirror, sameRotation), identity);
        }

        if (mirrored)
        {
            Assert.NotEqual(Render(sloped, Matrix3x2.CreateTranslation(7f, 3f), sameRotation), identity);
        }

        if (rotated)
        {
            Assert.NotEqual(Render(sloped, sameMirror, (1f, 0f, Vector2.Zero, 1f)), identity);
        }
    }

    /// <summary>a group of columns and a remainder, so both ways of drawing are used</summary>
    private static uint[] Render(bool sloped, Matrix3x2? mirrorBack, (float, float, Vector2, float)? rotation)
    {
        int columns = Vector<int>.Count + 3;
        uint[] screen = new uint[Width * Height];
        uint[] texture = new uint[TextureSize * TextureSize];
        for (int i = 0; i < texture.Length; i++)
            texture[i] = (uint)(i + 1);

        // padded: the renderer loads whole vectors past the last row and column it draws
        float[] rowDistances = new float[Height + 64];
        for (int y = 0; y < rowDistances.Length; y++)
            rowDistances[y] = 0.5f + y * 0.0137f;

        ushort[] runs = new ushort[columns];
        int[] from = new int[columns + 16];
        int[] to = new int[columns + 16];
        for (int i = 0; i < columns; i++)
            runs[i] = (ushort)(columns - i);
        Array.Fill(from, FromY);
        Array.Fill(to, ToY);

        MirrorInfo? mirror = mirrorBack is { } back ? new MirrorInfo { ViewId = 1, InverseTransform = back } : null;

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (float* rowDistancesPtr = rowDistances)
        fixed (ushort* runsPtr = runs)
        fixed (int* fromPtr = from)
        fixed (int* toPtr = to)
        {
            var eye = new EyeVectors(new Eye { Sin = 0.3f, Cos = 0.95f, X = 3f, Y = 5f, Z = 41f });
            var mapping = new FlatMapping(in eye, -41f, 0f, 0f, TextureSize, TextureSize - 1, TextureSize - 1, default(XyOpts), mirror,
                rotation, sloped ? Slope : null);
            var spans = new PlaneSpans(runsPtr, fromPtr, toPtr, 0, columns - 1);

            mapping.Draw<DrawSimplePixel>(in spans, rowDistancesPtr, texturePtr, screenPtr, Width);
        }

        return screen;
    }
}
