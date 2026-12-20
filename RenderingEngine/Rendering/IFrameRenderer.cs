using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Rendering;

// AI Assisted
internal unsafe interface IFrameRenderer : IDisposable
{
    void* Buffer { get; }

    void* DrawFrame(PlayerFrame playerStateSnapshot);
}
