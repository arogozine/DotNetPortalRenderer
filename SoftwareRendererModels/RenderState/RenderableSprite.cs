using SoftwareRendererModels.FixedState;
using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

// AI Assisted
[DebuggerDisplay("Id = {Id}, Index = {Index}")]
public abstract class RenderableSprite
{
    private SpriteDefinition? _sprite;

    // the sprite is shared with mirrored copies and is never changed while rendering. Per-view state is in SpriteFrame.
    public required SpriteDefinition Sprite
    {
        get => _sprite!;
        set
        {
            _sprite = value;
            Offset = default;
            SectorId = value?.SectorId ?? 0;
        }
    }

    /// <summary>where this sprite's <see cref="SpriteFrame"/> is kept. Map sprites use their position in the map, mirrored copies use negative indices.</summary>
    public int Index { get; set; }

    public int Id => Sprite.Id;
    /// <summary>the sector the sprite is in, found when the map is loaded</summary>
    public int SectorId { get; set; }

    /// <summary>how far the sprite has moved from where the map placed it</summary>
    public Vector2 Offset { get; private set; }

    public Vector2 Location => Sprite.Location + Offset;
    public Vector2 PointA => Sprite.PointA + Offset;
    public Vector2 PointB => Sprite.PointB + Offset;
    public float Angle => Sprite.Angle;
    public float Height => Sprite.Height;
    public short? Shade => Sprite.Shade;

    /// <summary>
    /// moves the sprite. <paramref name="sectorId"/> is the sector that <paramref name="location"/> is in.
    /// Must not be called while a frame is being drawn.
    /// </summary>
    public void MoveTo(Vector2 location, int sectorId)
    {
        Offset = location - Sprite.Location;
        SectorId = sectorId;
    }

    public void CopyPlacementFrom(RenderableSprite source)
    {
        Offset = source.Offset;
        SectorId = source.SectorId;
    }

    // the view starts with the sprite's own texture, width and ends
    public void InitializeFrame(ref SpriteFrame frame)
    {
        frame.Texture = Sprite.Texture;
        frame.Length = Sprite.Length;
        frame.PointA = PointA;
        frame.PointB = PointB;
        frame.Initialized = true;
    }

}
