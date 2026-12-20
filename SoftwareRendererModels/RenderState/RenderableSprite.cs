using SoftwareRendererModels.FixedState;
using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Id = {Id}, Index = {Index}")]
public abstract class RenderableSprite
{
    private SpriteDefinition? _sprite;
    private GameTextureInfo? _animationTexture;

    // AI Assisted: the sprite is shared with mirrored copies and is never changed while rendering. Per-view state is in SpriteFrame.
    public required SpriteDefinition Sprite
    {
        get => _sprite!;
        set
        {
            _sprite = value;
            _animationTexture = null;
            SectorId = value?.SectorId ?? 0;
        }
    }

    /// <summary>AI Assisted: where this sprite's <see cref="SpriteFrame"/> is kept. Map sprites use their position in the map, mirrored copies use negative indices.</summary>
    public int Index { get; set; }

    public int Id => Sprite.Id;
    /// <summary>AI Assisted: the sector the sprite is in, found when the map is loaded</summary>
    public int SectorId { get; set; }
    public Vector2 Location => Sprite.Location;
    public float Angle => Sprite.Angle;
    public float Height => Sprite.Height;
    public short? Shade => Sprite.Shade;

    // AI Assisted: the view starts with the sprite's own texture, width and ends
    public void InitializeFrame(ref SpriteFrame frame)
    {
        frame.Texture = Sprite.Texture;
        frame.Length = Sprite.Length;
        frame.PointA = Sprite.PointA;
        frame.PointB = Sprite.PointB;
        frame.Initialized = true;
    }

    // AI Assisted: shows another tile in this view only
    public void ShowTile(ref SpriteFrame frame, GameTexture tile)
    {
        if (_animationTexture?.Texture != tile)
            _animationTexture = Sprite.Texture.Copy(tile);
        frame.Texture = _animationTexture!;
    }
}
