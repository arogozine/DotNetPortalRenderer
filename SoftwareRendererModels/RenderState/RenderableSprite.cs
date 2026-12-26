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

    /// <summary>where this sprite's <c>SpriteFrame</c> is kept. Map sprites use their position in the map, mirrored copies use negative indices.</summary>
    public int Index { get; set; }

    public int Id => Sprite.Id;
    /// <summary>the sector the sprite is in, found when the map is loaded</summary>
    public int SectorId { get; private set; }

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

    /// <summary>the sprite for a definition, at position <paramref name="index"/> in the map</summary>
    public static RenderableSprite Create(SpriteDefinition sprite, int index) => sprite switch
    {
        WallSprite wallSprite => new RenderableWallSprite { Sprite = wallSprite, Index = index },
        FloorSprite floorSprite => new RenderableFloorSprite { Sprite = floorSprite, Index = index },
        _ => new RenderableBasicSprite { Sprite = sprite, Index = index }
    };

    public void CopyPlacementFrom(RenderableSprite source)
    {
        Offset = source.Offset;
        SectorId = source.SectorId;
    }
}
