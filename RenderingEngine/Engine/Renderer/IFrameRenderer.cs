using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Engine.Renderer;

// AI Assisted
internal unsafe interface IFrameRenderer : IDisposable
{
    void* Buffer { get; }

    void* DrawFrame(PlayerFrame playerStateSnapshot);
}
