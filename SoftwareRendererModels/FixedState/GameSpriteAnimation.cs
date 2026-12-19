using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Animations = {AnimationToAngleToTexture.Length}")]
public sealed class GameSpriteAnimation
{
    public required TextureAngle[][] AnimationToAngleToTexture { get; init; }

    // AI Assisted: seconds each animation frame is shown; 0 keeps the first frame
    public float FrameSeconds { get; init; }

    public TextureAngle[] this[int index]
    {
        get => AnimationToAngleToTexture[index];
    }
}
