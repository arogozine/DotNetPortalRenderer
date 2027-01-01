using RenderingEngine.Rendering.Textures;

namespace RenderingEngine;

// AI Assisted
/// <summary>
/// owns the render thread of a session and replaces it when the frame size changes
/// </summary>
public sealed class RenderHost : IDisposable
{
    private readonly GameSession _session;

    // the renderer is replaced on every resize, the decoded textures are kept
    private readonly TextureStore _textures = new();

    private GameRenderingThread? _thread;

    public RenderHost(GameSession session)
    {
        _session = session;
    }

    /// <summary>
    /// whether the render threads are kept on cores of their own. Without it the system places them,
    /// which can put both on one core.
    /// </summary>
    public bool PinThreads { get; init; } = true;

    public void Start(int width, int height)
    {
        Stop();

        // a thread that did not stop is kept, so that a second one is never started next to it
        if (_thread is not null)
        {
            throw new InvalidOperationException("The previous render thread is still running.");
        }

        _thread = new GameRenderingThread(_session, _textures, PinThreads);
        _thread.StartTheGameLoop(width, height);
    }

    public void Stop()
    {
        if (_thread is null || !_thread.StopTheGameLoop())
        {
            return;
        }

        _thread.Dispose();
        _thread = null;
    }

    public void RequestNextFrame()
    {
        _thread?.RequestNextFrame();
    }

    /// <summary>
    /// The frame buffer, or zero when there will be no frame
    /// </summary>
    public nint WaitForRenderedFrame() => _thread?.WaitForRenderedFrame() ?? nint.Zero;

    public void Dispose()
    {
        Stop();
    }
}
