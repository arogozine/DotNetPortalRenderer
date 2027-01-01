using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering;

// AI Assisted
internal sealed class BuildRenderer : PortalRenderer
{
    public BuildRenderer(int width, int height, TextureStore textures, ColumnRange? strip = null)
        : base(width, height, textures, static resources => new BuildRules(resources), strip)
    {
    }
}
