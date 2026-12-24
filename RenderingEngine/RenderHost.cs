namespace RenderingEngine;

// AI Assisted
/// <summary>
/// owns the render thread of a session and replaces it when the frame size changes
/// </summary>
public sealed class RenderHost : IDisposable
{
    private readonly GameSession _session;
    private GameRenderingThread? _thread;

    public RenderHost(GameSession session)
    {
        _session = session;
    }

    public void Start(int width, int height)
    {
        Stop();

        // a thread that did not stop is kept, so that a second one is never started next to it
        if (_thread is not null)
        {
            throw new InvalidOperationException("The previous render thread is still running.");
        }

        _thread = new GameRenderingThread(_session.ResourceType, _session.Map, _session.Assets, _session.Textures);
        _thread.StartTheGameLoop(width, height, _session.CaptureSnapshot());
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

    // TEMP sprite dump
    // public static void RequestSpriteDump() => Rendering.Sprites.SpriteDump.Request();

    public void RequestNextFrame()
    {
        _thread?.RequestNextFrame(_session.CaptureSnapshot());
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
