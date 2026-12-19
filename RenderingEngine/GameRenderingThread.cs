using RenderingEngine.Engine.Renderer;
using RenderingEngine.Engine;
using Tooling;
using SoftwareRendererModels;

namespace RenderingEngine;

public sealed unsafe class GameRenderingThread : IDisposable
{
    private readonly PortalEngine _engine;
    private readonly GameResourceType _gameResourceType;
    private CancellationTokenSource _engineLoopCancellationToken;
    private nint* _currentFrame = null;
    private Task? _engineLoopTask = null;

    private readonly SemaphoreSlim _startRenderingSemaphore = new(0, 1);
    private readonly SemaphoreSlim _renderedFrameSemaphore = new(0, 1);

    public GameRenderingThread(PortalEngine engine, GameResourceType gameResourceType)
    {
        _engine = engine;
        _engineLoopCancellationToken = new();
        _gameResourceType = gameResourceType;
    }

    [MemberNotNull(nameof(_engineLoopTask), nameof(_currentFrame))]
    private void MainEngineLoop(RenderableMap map, int width, int height, CancellationToken cancellationToken)
    {
        PortalRenderer renderer = _gameResourceType == GameResourceType.Doom ?
            new DoomRenderer(width, height, cancellationToken) { Sprites = map.Sprites, Sectors = map.Sectors } :
            new BuildRenderer(width, height, cancellationToken) { Sprites = map.Sprites, Sectors = map.Sectors };

        _engineLoopTask = Task.Factory
            .StartNew(TaskBody, cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)
            .ContinueWith(static (Task t) =>
            {
                AsyncLogger.Default.AddLog(LogSeverity.Error, "Engine Loop Thread Faulted", t.Exception);
                Debug.WriteLine(t.Exception);
                Debugger.Break();
            }, TaskContinuationOptions.OnlyOnFaulted);

        _currentFrame = (nint*)renderer.Buffer;

        return;

        void TaskBody() 
        {
            Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;

            while (!cancellationToken.IsCancellationRequested)
            {
                _startRenderingSemaphore.Wait(cancellationToken);
                _ = renderer.DrawFrame(_engine.PortalPlayerSnapshot());
                _ = _renderedFrameSemaphore.Release();
            }
        }
    }

    public void StopTheGameLoop()
    {
        _engineLoopCancellationToken.Cancel();
        _engineLoopCancellationToken.Dispose();
        _currentFrame = null;
    }

    public void StartTheGameLoop(RenderableMap map, int width, int height)
    {
        _engineLoopCancellationToken = new CancellationTokenSource();
        MainEngineLoop(map, width, height, _engineLoopCancellationToken.Token);
        _ = _startRenderingSemaphore.Release();
    }

    public nint WaitForRenderedFrame()
    {
        _renderedFrameSemaphore.Wait();

        if (_engineLoopTask == null)
        {
            return nint.Zero;
        }

        return (nint)_currentFrame;
    }

    public void RequestNextFrame()
    {
        _ = _startRenderingSemaphore.Release();
    }

    public void Dispose()
    {
        StopTheGameLoop();
    }
}
