using Tooling;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine;

/// <summary>
/// AI Assisted: runs a renderer on its own thread, one frame per request. No wait in this class is unbounded, and a
/// renderer that keeps failing stops the thread instead of taking down the process.
/// Single use: create a new instance to start again. All public members are called from the same thread.
/// The caller and the render thread take turns: <see cref="RequestNextFrame"/> hands the snapshot to the render thread, and it is
/// the caller's again once <see cref="WaitForRenderedFrame"/> has returned.
/// </summary>
internal sealed unsafe class GameRenderingThread : IDisposable
{
    internal const int MaxConsecutiveFailures = 3;

    private static readonly TimeSpan DefaultFrameTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultStopTimeout = TimeSpan.FromSeconds(5);

    private readonly Func<int, int, IFrameRenderer> _createRenderer;
    private readonly TimeSpan _frameTimeout;
    private readonly TimeSpan _stopTimeout;

    // AI Assisted: one semaphore per direction. A stop is a request with _stopping set, so it wins over a pending frame.
    private readonly SemaphoreSlim _requested = new(0);
    private readonly SemaphoreSlim _completed = new(0);

    // owned by the caller between a completion and the next request, and by the render thread in between
    private readonly PlayerFrame _snapshot = new();

    // keeps the frame buffer alive for as long as this instance
    private IFrameRenderer? _renderer;
    private Thread? _thread;
    private volatile bool _stopping;
    private volatile bool _exited;
    private volatile bool _faulted;
    private bool _frameInFlight;
    private bool _disposed;

    public GameRenderingThread(GameResourceType gameResourceType, RenderableMap map, AssetStore assets, TextureStore textures)
        : this((width, height) => CreateRenderer(gameResourceType, map, assets, textures, width, height), DefaultFrameTimeout, DefaultStopTimeout)
    {
    }

    internal GameRenderingThread(Func<int, int, IFrameRenderer> createRenderer, TimeSpan frameTimeout, TimeSpan stopTimeout)
    {
        _createRenderer = createRenderer;
        _frameTimeout = frameTimeout;
        _stopTimeout = stopTimeout;
    }

    private static PortalRenderer CreateRenderer(GameResourceType gameResourceType, RenderableMap map, AssetStore assets, TextureStore textures, int width, int height)
    {
        return gameResourceType == GameResourceType.Doom ?
            new DoomRenderer(width, height, assets, textures) { Sprites = map.Sprites, Sectors = map.Sectors } :
            new BuildRenderer(width, height, assets, textures) { Sprites = map.Sprites, Sectors = map.Sectors };
    }

    /// <summary>
    /// Creates the renderer, starts the thread and requests the first frame
    /// </summary>
    public void StartTheGameLoop(int width, int height, PlayerFrame player)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_thread is not null)
        {
            throw new InvalidOperationException("The render thread was already started.");
        }

        _renderer = _createRenderer(width, height);
        _thread = new Thread(RenderLoop)
        {
            IsBackground = true,
            Name = "Render",
            Priority = ThreadPriority.AboveNormal
        };

        RequestNextFrame(player);
        _thread.Start();
    }

    /// <summary>
    /// Copies <paramref name="player"/>, so the caller is free to change it afterwards.
    /// Call it again only after <see cref="WaitForRenderedFrame"/>, because the render thread owns the copy until then.
    /// </summary>
    public void RequestNextFrame(PlayerFrame player)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Debug.Assert(!_frameInFlight, "A frame was requested before the previous one was waited for.");

        _frameInFlight = true;
        player.CopyTo(_snapshot);
        _ = _requested.Release();
    }

    /// <summary>
    /// The frame buffer, or zero when there will be no frame: not started, stopped, failed, or timed out
    /// </summary>
    public nint WaitForRenderedFrame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_thread is null || _exited)
        {
            return nint.Zero;
        }

        if (!_completed.Wait(_frameTimeout))
        {
            AsyncLogger.Default.AddLog(LogSeverity.Error, "Timed out waiting for a frame");
            return nint.Zero;
        }

        _frameInFlight = false;

        return _faulted || _stopping || _exited ? nint.Zero : (nint)_renderer!.Buffer;
    }

    /// <summary>
    /// Stops the thread and waits for it. False when it did not stop in time and may still be rendering.
    /// </summary>
    public bool StopTheGameLoop()
    {
        if (_disposed || _thread is null)
        {
            return true;
        }

        _stopping = true;
        _ = _requested.Release();

        if (_thread.Join(_stopTimeout))
        {
            return true;
        }

        AsyncLogger.Default.AddLog(LogSeverity.Error, "Render thread did not stop in time");
        return false;
    }

    public void Dispose()
    {
        // a thread that is still running keeps using the semaphores
        if (_disposed || !StopTheGameLoop())
        {
            return;
        }

        _disposed = true;
        _requested.Dispose();
        _completed.Dispose();
    }

    private void RenderLoop()
    {
        IFrameRenderer renderer = _renderer!;

        try
        {
            int consecutiveFailures = 0;

            while (true)
            {
                _requested.Wait();

                // checked after waking, so a stop wins over a pending request
                if (_stopping)
                {
                    break;
                }

                try
                {
                    _ = renderer.DrawFrame(_snapshot);
                    consecutiveFailures = 0;
                }
                catch (Exception ex)
                {
                    AsyncLogger.Default.AddLog(LogSeverity.Error, "Frame rendering failed", ex);

                    if (++consecutiveFailures >= MaxConsecutiveFailures)
                    {
                        _faulted = true;
                        return;
                    }
                }

                _ = _completed.Release();
            }
        }
        catch (Exception ex)
        {
            _faulted = true;
            AsyncLogger.Default.AddLog(LogSeverity.Error, "Render thread failed", ex);
        }
        finally
        {
            try
            {
                renderer.Dispose();
            }
            catch (Exception ex)
            {
                AsyncLogger.Default.AddLog(LogSeverity.Error, "Renderer disposal failed", ex);
            }

            // wakes a caller that is waiting for a frame that will not come
            _exited = true;
            _ = _completed.Release();
        }
    }
}
