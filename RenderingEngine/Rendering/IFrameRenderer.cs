using RenderingEngine.Snapshot;

namespace RenderingEngine.Rendering;

// AI Assisted
internal unsafe interface IFrameRenderer : IDisposable
{
    void* Buffer { get; }

    /// <param name="snapshot">must not change until the frame is drawn</param>
    void* DrawFrame(FrameSnapshot snapshot);
}
