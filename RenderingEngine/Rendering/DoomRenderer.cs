using SoftwareRendererModels.FixedState;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering;

// AI Assisted
internal sealed class DoomRenderer : PortalRenderer
{
    public DoomRenderer(int width, int height, AssetStore assets, TextureStore textures)
        : base(width, height, assets, textures, static resources => new DoomRules(resources))
    {
    }
}
