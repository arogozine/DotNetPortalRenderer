using RenderingEngine.Snapshot;
using SoftwareRendererModels.Map;

namespace RenderingEngine.Rendering;

/// <summary>
/// what every pass reads to draw one frame. Built once per frame and passed by <c>in</c>.
/// The members are fields, so that reading one value never copies the whole eye.
/// AI Assisted
/// </summary>
internal readonly struct FrameContext
{
    public readonly Eye Eye;
    public readonly EyeVectors EyeV;

    /// <summary>counts frames. What is cached for a wall is valid for one number, whichever thread touched the wall last.</summary>
    public readonly int Frame;

    public readonly float AnimationSeconds;

    /// <summary>geometry, current state and mirror info</summary>
    public readonly SectorTable Sectors;

    /// <summary>the current state of the sprites. Can be longer than <see cref="SpriteCount"/>.</summary>
    public readonly SpriteState[] Sprites;

    /// <summary>how many of <see cref="Sprites"/> are in use</summary>
    public readonly int SpriteCount;

    public FrameContext(in Eye eye, int frame, float animationSeconds, in SectorTable sectors, SpriteState[] sprites, int spriteCount)
    {
        Eye = eye;
        EyeV = new EyeVectors(in eye);
        Frame = frame;
        AnimationSeconds = animationSeconds;
        Sectors = sectors;
        Sprites = sprites;
        SpriteCount = spriteCount;
    }
}
