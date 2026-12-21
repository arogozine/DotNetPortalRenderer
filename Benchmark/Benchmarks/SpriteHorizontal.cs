using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using RenderingEngine.Rendering.Pixels;
using System.Runtime.InteropServices;

namespace Benchmark.Benchmarks;

// AI Assisted
// one sprite drawn by the horizontal path, with level or uneven column ends
[SimpleJob(warmupCount: 6, iterationCount: 20)]
public unsafe class SpriteHorizontal
{
    private const int ScreenWidth = 640;
    private const int ScreenHeight = 400;
    private const int TextureSize = 128;
    private const int SpriteHeight = 256;

    private ushort* _repeatedCount;
    private uint* _screen;
    private uint* _texture;
    private uint* _from;
    private uint* _to;
    private uint* _textureX;
    private uint* _textureY;
    private uint* _textureYIncrement;

    [Params(16, 64, 256)]
    public int SpriteWidth { get; set; }

    [Params(false, true)]
    public bool Uneven { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);

        _repeatedCount = (ushort*)Allocate(ScreenWidth * sizeof(ushort));
        _screen = (uint*)Allocate(ScreenWidth * ScreenHeight * sizeof(uint));
        _texture = (uint*)Allocate(TextureSize * TextureSize * sizeof(uint));
        _from = (uint*)Allocate(ScreenWidth * sizeof(uint));
        _to = (uint*)Allocate(ScreenWidth * sizeof(uint));
        _textureX = (uint*)Allocate(ScreenWidth * sizeof(uint));
        _textureY = (uint*)Allocate(ScreenWidth * sizeof(uint));
        _textureYIncrement = (uint*)Allocate(ScreenWidth * sizeof(uint));

        // a quarter of the texels are transparent
        for (int i = 0; i < TextureSize * TextureSize; i++)
        {
            _texture[i] = random.Next(4) == 0 ? 0U : (uint)random.Next() | 0xFF000000;
        }

        for (int x = 0; x < SpriteWidth; x++)
        {
            _repeatedCount[x] = (ushort)(SpriteWidth - x);
            _from[x] = (uint)(32 + (Uneven ? random.Next(32) : 0));
            _to[x] = (uint)(32 + SpriteHeight - (Uneven ? random.Next(32) : 0));
            _textureX[x] = (uint)(x % TextureSize * TextureSize);
            _textureYIncrement[x] = (TextureSize << 16) / SpriteHeight;
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        foreach (nint pointer in new[] { (nint)_repeatedCount, (nint)_screen, (nint)_texture, (nint)_from, (nint)_to, (nint)_textureX, (nint)_textureY, (nint)_textureYIncrement })
        {
            NativeMemory.AlignedFree((void*)pointer);
        }
    }

    [Benchmark]
    public void Render()
    {
        // the renderer advances the texture positions
        new Span<uint>(_textureY, SpriteWidth).Clear();

        ICoreRenderer<DrawTransparentPixel>.RenderSpriteHorizontally(0, SpriteWidth - 1, ScreenWidth, _repeatedCount, _texture, _screen,
            _from, _to, _textureX, _textureY, _textureYIncrement);
    }

    private static void* Allocate(int bytes)
    {
        void* pointer = NativeMemory.AlignedAlloc((nuint)bytes, 64);
        NativeMemory.Clear(pointer, (nuint)bytes);

        return pointer;
    }
}
