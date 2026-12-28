using BenchmarkDotNet.Attributes;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;

namespace Benchmark.Benchmarks;

public enum ColumnWrap { PowerOfTwo, Tiled, Untiled }

public enum ColumnRows { Shared, Disjoint }

// AI Assisted
// one run of columns through the entry point of walls and wall sprites
[SimpleJob(warmupCount: 6, iterationCount: 20)]
[DisassemblyDiagnoser(maxDepth: 3)]
[MemoryDiagnoser]
public unsafe class ColumnKernels
{
    private const int Width = 1024;
    private const int Height = 512;
    private const int MaxRun = 32;

    private readonly BenchmarkMemory _memory = new();
    private uint* _screen;
    private uint* _texture;
    private uint* _top;
    private uint* _bottom;
    private uint* _texelX;
    private uint* _texelY;
    private uint* _texelYStart;
    private uint* _texelYStep;
    private ushort* _runs;
    private int _textureHeight;

    [Params(ColumnWrap.PowerOfTwo, ColumnWrap.Tiled, ColumnWrap.Untiled)]
    public ColumnWrap Wrap { get; set; }

    // a scalar group, a V128 group with a scalar rest, and V256 groups
    [Params(3, 7, 32)]
    public int RunLength { get; set; }

    [Params(ColumnRows.Shared, ColumnRows.Disjoint)]
    public ColumnRows Rows { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _textureHeight = Wrap == ColumnWrap.PowerOfTwo ? 64 : 48;

        _screen = _memory.Allocate<uint>(Width * Height);
        _texture = _memory.Allocate<uint>(MaxRun * _textureHeight);
        _top = _memory.Allocate<uint>(MaxRun);
        _bottom = _memory.Allocate<uint>(MaxRun);
        _texelX = _memory.Allocate<uint>(MaxRun);
        _texelY = _memory.Allocate<uint>(MaxRun);
        _texelYStart = _memory.Allocate<uint>(MaxRun);
        _texelYStep = _memory.Allocate<uint>(MaxRun);
        _runs = _memory.Allocate<ushort>(MaxRun);

        for (int i = 0; i < MaxRun * _textureHeight; i++)
        {
            _texture[i] = (uint)random.Next() | 0xFF000000;
        }

        for (int x = 0; x < RunLength; x++)
        {
            uint top = Rows == ColumnRows.Shared ? (uint)random.Next(0, 100) : (x & 1) == 0 ? 0U : 250U;
            _top[x] = top;
            _bottom[x] = top + (Rows == ColumnRows.Shared ? (uint)random.Next(150, 400) : 200U);
            _texelX[x] = (uint)(x * _textureHeight);
            _texelYStart[x] = (uint)random.Next(0, 20 << 16);
            // without tiling a column stays below two texture heights
            _texelYStep[x] = Wrap == ColumnWrap.Untiled ? (uint)random.Next(1 << 12, 1 << 13) : (uint)random.Next(1 << 14, 1 << 17);
            _runs[x] = (ushort)(RunLength - x);
        }
    }

    [GlobalCleanup]
    public void Cleanup() => _memory.Dispose();

    [Benchmark]
    public void Simple() => Draw<DrawSimplePixel>();

    [Benchmark]
    public void Transparent() => Draw<DrawTransparentPixel>();

    private void Draw<TPixel>() where TPixel : IDrawPixel
    {
        // the renderer advances the texture positions
        new Span<uint>(_texelYStart, RunLength).CopyTo(new Span<uint>(_texelY, RunLength));

        var spans = new TexturedSpans(_top, _bottom, _texelX, _texelY, _texelYStep, _runs, 0, RunLength - 1);
        SpanDrawer.DrawColumns<TPixel>(in spans, _texture, _screen, Width, _textureHeight, Wrap != ColumnWrap.Untiled);
    }
}
