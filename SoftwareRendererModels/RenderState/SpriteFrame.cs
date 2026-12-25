using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

// AI Assisted
/// <summary>
/// the state of one sprite in one view. Written every frame by the sprite helper and read by the sprite draw path.
/// Kept in <see cref="RenderingEngine.Rendering.Memory.SpriteFrameBuffer"/>, not on the sprite, so the sprite can be shared.
/// </summary>
public struct SpriteFrame
{
    public bool Initialized;
    public GameTextureInfo Texture;
    public float Length;
    public Vector2 PointA;
    public Vector2 PointB;
    /// <summary>the view shown has another tile than the sprite's own, so the ends follow its width</summary>
    public bool ViewResized;
    public float AngleToPlayer;
    /// <summary>the mirroring of the view shown. <see cref="Flipped"/> starts from it and is changed by projection.</summary>
    public bool ViewFlipped;
    public bool IntersectsView;
    public Vector2 Rotated;
    public Vector2 R1;
    public Vector2 R2;
    public Vector2 R3;
    public Vector2 R4;
    /// <summary>heights relative to the eye. Equal for a floor sprite.</summary>
    public float Bottom;
    public float Top;
    public float DistanceMax;
    public float DistanceMin;
    public bool Flipped;
    public int XLeft;
    public int XRight;
    public int YLeftCeil;
    public int YLeftFloor;
    public int YRightCeil;
    public int YRightFloor;
    /// <summary>where the sprite clipper keeps the columns, and the range of the portal layers that draw the sprite</summary>
    public int LayerStart;
    public int NearLayer;
    public int FarLayer;

    public void CopyViewFrom(in SpriteFrame source)
    {
        Texture = source.Texture;
        Length = source.Length;
        PointA = source.PointA;
        PointB = source.PointB;
        ViewResized = source.ViewResized;
        Initialized = true;
    }
}
