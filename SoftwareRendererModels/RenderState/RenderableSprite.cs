using SoftwareRendererModels.FixedState;
using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Id = {Id}, Texture = {Texture.Name}")]
public abstract class RenderableSprite
{
    private SpriteDefinition? _sprite;
    private GameTextureInfo? _animationTexture;

    // AI Assisted: the sprite is shared with mirrored copies and is never changed while rendering. The view below is this copy's own.
    public required SpriteDefinition Sprite
    {
        get => _sprite!;
        set
        {
            _sprite = value;
            _animationTexture = null;
            SectorId = value?.SectorId ?? 0;
            Texture = value?.Texture!;
            Length = value?.Length ?? 0f;
            PointA = value?.PointA ?? default;
            PointB = value?.PointB ?? default;
        }
    }

    public int Id => Sprite.Id;
    /// <summary>AI Assisted: the sector the sprite is in, found when the map is loaded</summary>
    public int SectorId { get; set; }
    public Vector2 Location => Sprite.Location;
    public float Angle => Sprite.Angle;
    public float Height => Sprite.Height;
    public short? Shade => Sprite.Shade;

    /// <summary>AI Assisted: the texture shown for this view, which can differ from the sprite's own</summary>
    public GameTextureInfo Texture { get; private set; } = null!;

    /// <summary>AI Assisted: the width of the sprite in this view</summary>
    public float Length { get; private set; }

    /// <summary>AI Assisted: the ends of the sprite in this view</summary>
    public Vector2 PointA { get; private set; }

    /// <summary>AI Assisted: the ends of the sprite in this view</summary>
    public Vector2 PointB { get; private set; }

    public float AngleToPlayer { get; set; }

    public bool IntersectsView { get; set; }
    public Vector2 Rotated { get; set; }

    public Vector2 R1 { get; set; }
    public Vector2 R2 { get; set; }

    /// <summary>AI Assisted: height difference to the eye, used to order sprites at the same depth</summary>
    public float SortHeight { get; set; }

    public float DistanceMax { get; set; }
    public float DistanceMin { get; set; }
    public bool Flipped { get; set; }
    public int XLeft { get; set; }
    public int XRight { get; set; }

    // AI Assisted: shows another tile in this view only
    public void ShowTile(GameTexture tile)
    {
        if (_animationTexture?.Texture != tile)
            _animationTexture = Sprite.Texture.Copy(tile);
        Texture = _animationTexture!;
    }

    // AI Assisted
    public void SetExtent(float length, Vector2 pointA, Vector2 pointB)
    {
        Length = length;
        PointA = pointA;
        PointB = pointB;
    }

    // AI Assisted: takes the view of the copy this sprite was made from, for a mirrored view
    public void CopyViewFrom(RenderableSprite source)
    {
        SectorId = source.SectorId;
        Texture = source.Texture;
        Length = source.Length;
        PointA = source.PointA;
        PointB = source.PointB;
    }
}
