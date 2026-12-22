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
    public float AngleToPlayer;
    public bool IntersectsView;
    public Vector2 Rotated;
    public Vector2 R1;
    public Vector2 R2;
    public Vector2 R3;
    public Vector2 R4;
    /// <summary>heights relative to the eye. Equal for a floor sprite.</summary>
    public float SortBottom;
    public float SortTop;
    public float DistanceMax;
    public float DistanceMin;
    public bool Flipped;
    public int XLeft;
    public int XRight;
    public int YLeftCeil;
    public int YLeftFloor;
    public int YRightCeil;
    public int YRightFloor;

    public void CopyViewFrom(in SpriteFrame source)
    {
        Texture = source.Texture;
        Length = source.Length;
        PointA = source.PointA;
        PointB = source.PointB;
        Initialized = true;
    }
}
