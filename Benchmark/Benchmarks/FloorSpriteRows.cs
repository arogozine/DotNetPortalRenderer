using BenchmarkDotNet.Attributes;
using System.Numerics;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Sprites;
using RenderingEngine.Snapshot;

namespace Benchmark.Benchmarks;

// AI Assisted
// one floor sprite, 256 columns wide
[SimpleJob(warmupCount: 6, iterationCount: 20)]
[DisassemblyDiagnoser(maxDepth: 3)]
[MemoryDiagnoser]
public unsafe class FloorSpriteRows
{
    private const int Width = 640;
    private const int Height = 400;
    private const int Columns = 256;
    private const int TextureSize = 64;

    private readonly BenchmarkMemory _memory = new();
    private uint* _screen;
    private uint* _texture;
    private float* _rowDistances;
    private ushort* _runs;
    private int* _top;
    private int* _bottom;

    [Params(RowShape.Level, RowShape.Uneven, RowShape.SplitGroup)]
    public RowShape Shape { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);

        _screen = _memory.Allocate<uint>(Width * Height);
        _texture = _memory.Allocate<uint>(TextureSize * TextureSize);
        _rowDistances = _memory.Allocate<float>(Height + 64);
        _runs = _memory.Allocate<ushort>(Width);
        _top = _memory.Allocate<int>(Width);
        _bottom = _memory.Allocate<int>(Width);

        // a quarter of the texels are transparent
        for (int i = 0; i < TextureSize * TextureSize; i++)
        {
            _texture[i] = random.Next(4) == 0 ? 0U : (uint)random.Next() | 0xFF000000;
        }

        for (int y = 0; y < Height; y++)
        {
            int lower = (Height / 2) - y;
            _rowDistances[y] = Height / (float)(lower == 0 ? 1 : lower);
        }

        for (int x = 0; x < Columns; x++)
        {
            (_top[x], _bottom[x]) = RowShapes.Of(Shape, x);
            _runs[x] = (ushort)(Columns - x);
        }
    }

    [GlobalCleanup]
    public void Cleanup() => _memory.Dispose();

    [Benchmark]
    public void Transparent() => Draw<DrawTransparentPixel>();

    [Benchmark]
    public void Alpha() => Draw<DrawAlphaPixel>();

    private void Draw<TPixel>() where TPixel : IDrawPixel
    {
        var eye = new EyeVectors(new Eye { Sin = 0.3f, Cos = 0.95f, X = 3f, Y = 5f });
        var mapping = new FloorSpriteMapping(in eye, -41f, TextureSize, TextureSize, MathF.Atan2(0.6f, 0.8f), Vector2.Zero,
            xScale: 2f, yScale: 2f);
        var spans = new PlaneSpans(_runs, _top, _bottom, 0, Columns - 1);

        mapping.Draw<TPixel>(in spans, _rowDistances, _texture, _screen, Width);
    }
}
