using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteViewSelectorTests
{
    private readonly SpriteViewSelector _selector = new(new SpriteFrameBuffer());

    private sealed class TestTexture : GameTexture
    {
        public TestTexture(int width) : base($"tile{width}", width, 8)
        {
        }
    }

    private static SpriteDefinition Definition(int width, float? xScale, params int[][] frameWidths) => new()
    {
        Id = 1,
        Location = default,
        Angle = 0f,
        Height = 0f,
        Texture = new GameTextureInfo
        {
            Texture = new TestTexture(width),
            XOffset = 0,
            YOffset = 0,
            Alpha = 1f,
            XScale = xScale,
            YScale = null,
            Palette = 0,
            RenderingOptions = TextureRenderingOptions.None
        },
        AnimationAngle = frameWidths.Length == 0 ? null : new GameSpriteAnimation
        {
            AnimationToAngleToTexture = [.. frameWidths.Select(static widths =>
                widths.Select(static (w, i) => new TextureAngle(i, new TestTexture(w), false)).ToArray())],
            FrameSeconds = 1f
        }
    };

    [Fact]
    public void WidestView_SpriteWithoutViews_IsItsOwnWidth()
    {
        Assert.Equal(16f, _selector.WidestView(Definition(16, null)));
    }

    [Fact]
    public void WidestView_AnimatedSprite_IsTheWidestTileOfAllFramesAndAngles()
    {
        SpriteDefinition sprite = Definition(16, null, [16, 24], [40, 8]);

        Assert.Equal(40f, _selector.WidestView(sprite));
        // the second call is answered from the cache
        Assert.Equal(40f, _selector.WidestView(sprite));
    }

    [Fact]
    public void WidestView_ScaledSprite_ScalesTheViews()
    {
        Assert.Equal(20f, _selector.WidestView(Definition(16, 0.5f, [40])));
    }
}
