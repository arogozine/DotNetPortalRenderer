using RenderingEngine.Snapshot;

namespace RenderingEngine.Rendering;

// AI Assisted
internal unsafe interface IFrameRenderer : IDisposable
{
    void* Buffer { get; }

    void* DrawFrame(in Eye eye, float animationSeconds);
}
