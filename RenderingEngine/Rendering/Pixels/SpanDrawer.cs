using SoftwareRendererModels.FixedState;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Pixels;

/// <summary>
/// the one way to draw <see cref="TexturedSpans"/>: picks the core renderer for the texture
/// AI Assisted
/// </summary>
internal static unsafe class SpanDrawer
{
    /// <summary>the form of a texture that column renderers sample, which is rotated so a column is contiguous</summary>
    public static TextureTransform ColumnTransform(TextureRenderingOptions options, bool mirrored = false)
    {
        var transform = TextureTransform.Rotated;

        if (options.IsFlippedY)
        {
            transform |= TextureTransform.FlippedY;
        }

        if (options.IsFlippedX ^ mirrored)
        {
            transform |= TextureTransform.FlippedX;
        }

        return transform;
    }

    /// <param name="tiled">whether a texture that is not a power of two high repeats vertically</param>
    public static void DrawColumns<TPixel>(in TexturedSpans spans, uint* texturePtr, uint* screenPtr, int screenWidth,
        int textureHeight, bool tiled)
        where TPixel : IDrawPixel
    {
        if (SharedHelpers.IsPowerOfTwo(textureHeight))
        {
            CoreRendererForPowTextures<TPixel>.RenderWall(spans.FromX, spans.ToX, (uint)screenWidth, textureHeight, spans.RunsPtr,
                texturePtr, screenPtr, spans.TopPtr, spans.BottomPtr, spans.TexelXPtr, spans.TexelYPtr, spans.TexelYStepPtr);
        }
        else if (tiled)
        {
            CoreRendererForOddTextures<TPixel>.RenderWall(spans.FromX, spans.ToX, (uint)screenWidth, textureHeight, spans.RunsPtr,
                texturePtr, screenPtr, spans.TopPtr, spans.BottomPtr, spans.TexelXPtr, spans.TexelYPtr, spans.TexelYStepPtr);
        }
        else
        {
            CoreRendererForUntiledTextures<TPixel>.RenderWall(spans.FromX, spans.ToX, (uint)screenWidth, textureHeight, spans.RunsPtr,
                texturePtr, screenPtr, spans.TopPtr, spans.BottomPtr, spans.TexelXPtr, spans.TexelYPtr, spans.TexelYStepPtr);
        }
    }

    /// <summary>draws along rows, for spans whose columns share their rows and texel step</summary>
    public static void DrawRows<TPixel>(in TexturedSpans spans, uint* texturePtr, uint* screenPtr, int screenWidth)
        where TPixel : IDrawPixel
    {
        ICoreRenderer<TPixel>.RenderSpriteHorizontally(spans.FromX, spans.ToX, (uint)screenWidth, spans.RunsPtr,
            texturePtr, screenPtr, spans.TopPtr, spans.BottomPtr, spans.TexelXPtr, spans.TexelYPtr, spans.TexelYStepPtr);
    }
}
