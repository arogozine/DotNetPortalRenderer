using SoftwareRendererModels.FixedState;

namespace RenderingEngine.Rendering;

internal sealed class DoomRenderer : PortalRenderer
{
    // AI Assisted
    public DoomRenderer(int width, int height, AssetStore assets)
        : base(width, height, assets, static resources => new DoomRules(resources))
    {
    }
}
