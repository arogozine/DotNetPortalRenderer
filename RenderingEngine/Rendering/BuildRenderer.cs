using SoftwareRendererModels.FixedState;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering;

internal sealed class BuildRenderer : PortalRenderer
{
    // AI Assisted
    public BuildRenderer(int width, int height, AssetStore assets, TextureStore textures)
        : base(width, height, assets, textures, static resources => new BuildRules(resources))
    {
    }
}
