using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>
/// the state of one sprite in one view. Filled in by the sprite stages, from view selection to layer clipping, and read by the sorter and the draw path.
/// Kept in <see cref="SpriteFrameBuffer"/>, not on the sprite, so the sprite can be shared.
/// </summary>
internal struct SpriteFrame
{
    /// <summary>what the slot shows. Null until a sprite is placed in it.</summary>
    public MapSprite Sprite;
    public GameTextureInfo Texture;
    public float Length;
    public Vector2 PointA;
    public Vector2 PointB;
    /// <summary>the view shown has another tile than the sprite's own, so the ends follow its width</summary>
    public bool ViewResized;
    /// <summary>the mirroring of the view shown. <see cref="Flipped"/> starts from it.</summary>
    public bool ViewFlipped;
    public bool IntersectsView;
    /// <summary>the centre in camera space</summary>
    public Vector2 Rotated;
    /// <summary>in camera space. An upright sprite has its ends in R1 and R2, which projection orders left to right. A floor sprite has four corners.</summary>
    public Vector2 R1;
    public Vector2 R2;
    public Vector2 R3;
    public Vector2 R4;
    /// <summary>heights relative to the eye. Equal for a floor sprite.</summary>
    public float Bottom;
    public float Top;
    /// <summary>the depth range of a floor sprite</summary>
    public float DistanceMax;
    public float DistanceMin;
    /// <summary>whether the image is drawn mirrored left to right. Projection decides it anew for wall sprites.</summary>
    public bool Flipped;
    /// <summary>the mirrored view looked through, null for the player's own</summary>
    public MirrorView? View;
    public int XLeft;
    public int XRight;
    public int YLeftCeil;
    public int YLeftFloor;
    public int YRightCeil;
    public int YRightFloor;
    /// <summary>where the sprite clipper keeps what each layer sees of the sprite</summary>
    public int LayerStart;
    /// <summary>the nearest and farthest portal layers that draw the sprite</summary>
    public int NearLayer;
    public int FarLayer;
}
