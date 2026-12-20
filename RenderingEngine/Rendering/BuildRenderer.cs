using SoftwareRendererModels.FixedState;

namespace RenderingEngine.Rendering;

internal sealed class BuildRenderer : PortalRenderer
{
    // AI Assisted
    public BuildRenderer(int width, int height, AssetStore assets)
        : base(width, height, assets, static resources => new BuildRules(resources))
    {
    }
}
