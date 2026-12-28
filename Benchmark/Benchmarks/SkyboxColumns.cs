using BenchmarkDotNet.Attributes;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Skybox;

namespace Benchmark.Benchmarks;

// AI Assisted
// a sky over the whole width of the screen, with a power of two texture and another size
[SimpleJob(warmupCount: 6, iterationCount: 20)]
[DisassemblyDiagnoser(maxDepth: 3)]
[MemoryDiagnoser]
public unsafe class SkyboxColumns
{
    private const int Width = 640;
    private const int Height = 400;

    private readonly BenchmarkMemory _memory = new();
    private uint* _screen;
    private uint* _texture;
    private float* _angles;
    private ushort* _runs;
    private int* _top;
    private int* _bottom;
    private int* _ceilingStart;
    private int* _floorEnd;

    [Params(RowShape.Level, RowShape.Uneven, RowShape.SplitGroup)]
    public RowShape Shape { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);

        _screen = _memory.Allocate<uint>(Width * Height);
        _texture = _memory.Allocate<uint>(256 * 128);
        _angles = _memory.Allocate<float>(Width);
        _runs = _memory.Allocate<ushort>(Width);
        _top = _memory.Allocate<int>(Width);
        _bottom = _memory.Allocate<int>(Width);
        _ceilingStart = _memory.Allocate<int>(Width);
        _floorEnd = _memory.Allocate<int>(Width);

        for (int i = 0; i < 256 * 128; i++)
        {
            _texture[i] = (uint)random.Next() | 0xFF000000;
        }

        for (int x = 0; x < Width; x++)
        {
            (_top[x], _bottom[x]) = RowShapes.Of(Shape, x);
            _floorEnd[x] = Height;
            _angles[x] = MathF.Atan((2f * x / Width) - 1f);
            _runs[x] = (ushort)(Width - x);
        }
    }

    [GlobalCleanup]
    public void Cleanup() => _memory.Dispose();

    [Benchmark]
    public void PowerOfTwo() =>
        SkyboxPass.RenderSkybox<PowerOfTwoWrap>(0.4f, 4, _runs, _angles, _screen, _texture, 0, Width - 1,
            _top, _bottom, _ceilingStart, _floorEnd, Width, 256, 128f / Height);

    [Benchmark]
    public void OtherSize() =>
        SkyboxPass.RenderSkybox<ModuloWrap>(0.4f, 4, _runs, _angles, _screen, _texture, 0, Width - 1,
            _top, _bottom, _ceilingStart, _floorEnd, Width, 240, 100f / Height);
}
