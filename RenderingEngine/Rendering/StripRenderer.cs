using System.Runtime.ExceptionServices;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Threading;
using RenderingEngine.Snapshot;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;

namespace RenderingEngine.Rendering;

/// <summary>
/// Draws a frame as vertical strips of the screen, each from start to finish on one thread: the calling thread, and one
/// more thread for every strip after the first. Each strip has its own <see cref="PortalRenderer"/>. They share the map,
/// the textures and the screen memory, and only write to their own columns of the frame buffer.
/// AI Assisted
/// </summary>
internal sealed unsafe class StripRenderer : IFrameRenderer
{
    internal const int DefaultStripCount = 2;

    // with 4 byte pixels this is a cache line, so that two threads do not write to the same one
    private const int EdgeAlignment = 16;

    private readonly ScreenMemory _screen;
    private readonly PortalRenderer[] _strips;
    private readonly RenderWorker[] _workers;

    // a core for each thread, the calling thread's first. Empty when the threads are left to the system.
    private readonly ulong[] _cores;
    private int _pinnedThreadId;  // the calling thread that was last put on its core

    // of the frame being drawn. Set before the workers are woken.
    private FrameSnapshot _snapshot = null!;
    private int _nextStrip;
    private ExceptionDispatchInfo? _failure;

    private bool _disposed;

    /// <param name="pinThreads">
    /// keeps each thread on a core of its own, if there are enough that run two threads. That includes the thread that calls
    /// <see cref="DrawFrame"/>, and it stays there, so only set it when that thread does nothing but render.
    /// </param>
    public StripRenderer(GameResourceType gameResourceType, MapData map, TextureStore textures, int width, int height,
        int stripCount = DefaultStripCount, bool pinThreads = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stripCount);

        _screen = new ScreenMemory(width, height);
        _strips = new PortalRenderer[stripCount];

        for (int i = 0; i < stripCount; i++)
        {
            _strips[i] = PortalRenderer.Create(gameResourceType, map, textures, width, height,
                StripOf(width, stripCount, i), _screen);
        }

        ulong[] cores = pinThreads && stripCount > 1 ? ProcessorCores.WithSiblings() : [];
        _cores = cores.Length >= stripCount ? cores[..stripCount] : [];

        _workers = new RenderWorker[stripCount - 1];

        for (int i = 0; i < _workers.Length; i++)
        {
            _workers[i] = new RenderWorker(DrawRemainingStrips, _cores.Length > 0 ? _cores[i + 1] : 0);
        }
    }

    public void* Buffer => _screen.Buffer;

    /// <summary>how long the sprites and transparent walls of the last frame took in the slowest strip</summary>
    internal long SpriteStageTicks
    {
        get
        {
            long longest = 0;

            foreach (PortalRenderer strip in _strips)
            {
                longest = Math.Max(longest, strip.SpriteStageTicks);
            }

            return longest;
        }
    }

    /// <summary>
    /// the columns of one strip. Strips are about as wide as each other, and can be empty when the screen is narrow.
    /// </summary>
    internal static ColumnRange StripOf(int width, int stripCount, int index)
    {
        return new ColumnRange(Edge(index), Edge(index + 1));

        int Edge(int i) => i == stripCount ? width : (width * i / stripCount) & ~(EdgeAlignment - 1);
    }

    /// <exception cref="Exception">the first failure of a strip, once every strip has finished</exception>
    public void* DrawFrame(FrameSnapshot snapshot)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_cores.Length > 0 && _pinnedThreadId != Environment.CurrentManagedThreadId)
        {
            _pinnedThreadId = Environment.CurrentManagedThreadId;
            _ = ProcessorCores.TryPinCurrentThread(_cores[0]);
        }

        _snapshot = snapshot;
        _nextStrip = 0;
        _failure = null;

        int started = 0;

        try
        {
            for (; started < _workers.Length; started++)
            {
                _workers[started].Start();
            }

            DrawRemainingStrips();
        }
        finally
        {
            // no thread may still be drawing when the caller gets control back
            for (int i = 0; i < started; i++)
            {
                _workers[i].Wait();
            }
        }

        _failure?.Throw();

        return Buffer;
    }

    // runs on every thread of a frame until there is no strip left to take
    private void DrawRemainingStrips()
    {
        int next;

        while ((next = Interlocked.Increment(ref _nextStrip) - 1) < _strips.Length)
        {
            try
            {
                _ = _strips[next].DrawFrame(_snapshot);
            }
            catch (Exception ex)
            {
                // the other strips are still drawn
                _ = Interlocked.CompareExchange(ref _failure, ExceptionDispatchInfo.Capture(ex), null);
            }
        }
    }

    /// <summary>
    /// stops the threads and frees the native memory. Must not be called while a frame is being drawn,
    /// and <see cref="Buffer"/> is not valid afterwards.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (RenderWorker worker in _workers)
        {
            worker.Dispose();
        }

        foreach (PortalRenderer strip in _strips)
        {
            strip.Dispose();
        }

        _screen.Dispose();
    }
}
