using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Mirrors;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>the player looking at the map, directly or through a mirror</summary>
internal readonly struct SpriteCamera
{
    private readonly float _sin;
    private readonly float _cos;
    private readonly float _x;
    private readonly float _y;

    public SpriteCamera(PlayerFrame player, MirrorView? view = null)
    {
        (_sin, _cos, _x, _y) = (player.Sin, player.Cos, player.X, player.Y);
        View = view;
        AnimationSeconds = player.AnimationSeconds;

        Vector2 position = new(_x, _y);
        Vector2 screenRight = new(_sin, -_cos);

        Eye = view is null ? position : Vector2.Transform(position, view.InverseTransform);
        BillboardAxis = view is null ? screenRight : Vector2.TransformNormal(screenRight, view.InverseTransform);
    }

    /// <summary>the mirrored view looked through, null for the player's own</summary>
    public MirrorView? View { get; }

    /// <summary>whether the view shows the map reversed, after an odd number of reflections</summary>
    public bool Mirrored => View?.Flipped ?? false;

    /// <summary>where the sprites are seen from, in map coordinates</summary>
    public Vector2 Eye { get; }

    /// <summary>screen x as a direction in the map</summary>
    public Vector2 BillboardAxis { get; }

    public float AnimationSeconds { get; }

    /// <summary>a point of the map in camera space (x, depth), reflected first when looking through a mirror</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector2 ToCamera(Vector2 point)
    {
        if (View is not null)
        {
            point = Vector2.Transform(point, View.Transform);
        }

        return Geometry2D.RotateVertex(point.X, point.Y, _sin, _cos, _x, _y);
    }
}
