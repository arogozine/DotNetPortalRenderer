using RenderingEngine.Engine.Renderer;
using Tooling;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;

namespace RenderingEngine;

/// <summary>
/// AI Assisted: runs a renderer on its own thread, one frame per request. No wait in this class is unbounded, and a
/// renderer that keeps failing stops the thread instead of taking down the process.
/// Single use: create a new instance to start again. All public members are called from the same thread.
/// </summary>
internal sealed unsafe class GameRenderingThread : IDisposable
{
    internal const int MaxConsecutiveFailures = 3;

    private static readonly TimeSpan DefaultFrameTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultStopTimeout = TimeSpan.FromSeconds(5);

    private readonly Func<int, int, IFrameRenderer> _createRenderer;
    private readonly TimeSpan _frameTimeout;
    private readonly TimeSpan _stopTimeout;

    private readonly AutoResetEvent _frameRequested = new(false);
    private readonly AutoResetEvent _frameCompleted = new(false);
    private readonly ManualResetEvent _stopRequested = new(false);
    private readonly ManualResetEvent _exited = new(false);
    private readonly WaitHandle[] _stopOrRequest;
    private readonly WaitHandle[] _completedOrExited;

    private readonly Lock _snapshotLock = new();
    private readonly PlayerFrame _pendingSnapshot = new();
    private readonly PlayerFrame _activeSnapshot = new();

    // keeps the frame buffer alive for as long as this instance
    private IFrameRenderer? _renderer;
    private Thread? _thread;
    private volatile bool _faulted;
    private bool _disposed;

    public GameRenderingThread(GameResourceType gameResourceType, RenderableMap map, AssetStore assets)
        : this((width, height) => CreateRenderer(gameResourceType, map, assets, width, height), DefaultFrameTimeout, DefaultStopTimeout)
    {
    }

    internal GameRenderingThread(Func<int, int, IFrameRenderer> createRenderer, TimeSpan frameTimeout, TimeSpan stopTimeout)
    {
        _createRenderer = createRenderer;
        _frameTimeout = frameTimeout;
        _stopTimeout = stopTimeout;
        _stopOrRequest = [_stopRequested, _frameRequested];
        _completedOrExited = [_frameCompleted, _exited];
    }

    private static PortalRenderer CreateRenderer(GameResourceType gameResourceType, RenderableMap map, AssetStore assets, int width, int height)
    {
        return gameResourceType == GameResourceType.Doom ?
            new DoomRenderer(width, height, assets) { Sprites = map.Sprites, Sectors = map.Sectors } :
            new BuildRenderer(width, height, assets) { Sprites = map.Sprites, Sectors = map.Sectors };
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
    /// Copies <paramref name="player"/>, so the caller is free to change it afterwards
    /// </summary>
    public void RequestNextFrame(PlayerFrame player)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_snapshotLock)
        {
            player.CopyTo(_pendingSnapshot);
        }

        _ = _frameRequested.Set();
    }

    /// <summary>
    /// The frame buffer, or zero when there will be no frame: not started, stopped, failed, or timed out
    /// </summary>
    public nint WaitForRenderedFrame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_thread is null)
        {
            return nint.Zero;
        }

        if (WaitHandle.WaitAny(_completedOrExited, _frameTimeout) == WaitHandle.WaitTimeout)
        {
            AsyncLogger.Default.AddLog(LogSeverity.Error, "Timed out waiting for a frame");
            return nint.Zero;
        }

        return _faulted || _stopRequested.WaitOne(0) ? nint.Zero : (nint)_renderer!.Buffer;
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

        _ = _stopRequested.Set();

        if (_thread.Join(_stopTimeout))
        {
            return true;
        }

        AsyncLogger.Default.AddLog(LogSeverity.Error, "Render thread did not stop in time");
        return false;
    }

    public void Dispose()
    {
        // a thread that is still running keeps using the events
        if (_disposed || !StopTheGameLoop())
        {
            return;
        }

        _disposed = true;
        _frameRequested.Dispose();
        _frameCompleted.Dispose();
        _stopRequested.Dispose();
        _exited.Dispose();
    }

    private void RenderLoop()
    {
        IFrameRenderer renderer = _renderer!;

        try
        {
            int consecutiveFailures = 0;

            // the stop event is first, so it wins over a pending request
            while (WaitHandle.WaitAny(_stopOrRequest) != 0)
            {
                lock (_snapshotLock)
                {
                    _pendingSnapshot.CopyTo(_activeSnapshot);
                }

                try
                {
                    _ = renderer.DrawFrame(_activeSnapshot);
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

                _ = _frameCompleted.Set();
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

            _ = _exited.Set();
        }
    }
}
