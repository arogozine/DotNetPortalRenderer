using SoftwareRendererModels.Map;

namespace RenderingEngine.Snapshot;

/// <summary>
/// everything that can change between two frames, copied from the session so that it can move on while the frame is drawn.
/// Reused from one frame to the next: whoever draws a frame owns it until the frame is done.
/// AI Assisted
/// </summary>
internal sealed class FrameSnapshot
{
    public Eye Eye;
    public float AnimationSeconds;

    /// <summary>by <see cref="MapSector.StateId"/></summary>
    public SectorState[] Sectors { get; private set; } = [];

    /// <summary>can be longer than <see cref="SpriteCount"/></summary>
    public SpriteState[] Sprites { get; private set; } = [];

    public int SpriteCount { get; private set; }

    public void CopyStates(scoped ReadOnlySpan<SectorState> sectors, ReadOnlySpan<SpriteState> sprites)
    {
        if (Sectors.Length != sectors.Length)
        {
            Sectors = new SectorState[sectors.Length];
        }

        if (Sprites.Length < sprites.Length)
        {
            Sprites = new SpriteState[Math.Max(sprites.Length, Sprites.Length * 2)];
        }

        sectors.CopyTo(Sectors);
        sprites.CopyTo(Sprites);
        SpriteCount = sprites.Length;
    }
}
