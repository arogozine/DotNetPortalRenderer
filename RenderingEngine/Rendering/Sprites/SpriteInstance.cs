using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// a sprite as one view shows it.
/// AI Assisted
/// </summary>
/// <param name="StateIndex">where the state of the sprite is in <see cref="FrameContext.Sprites"/></param>
/// <param name="FrameIndex">
/// where its frame is in <see cref="SpriteFrameBuffer"/>. The same as the state's, except for a mirrored copy, which has a negative one.
/// </param>
internal readonly record struct SpriteInstance(int StateIndex, int FrameIndex);
