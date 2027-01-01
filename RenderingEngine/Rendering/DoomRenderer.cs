using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering;

// AI Assisted
internal sealed class DoomRenderer : PortalRenderer
{
    public DoomRenderer(int width, int height, TextureStore textures, ColumnRange? strip = null, ScreenMemory? screen = null)
        : base(width, height, textures, static resources => new DoomRules(resources), strip, screen)
    {
    }
}
