using System.Numerics;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>
/// the columns one wall claimed, its line in camera space, and the mirrored view it is part of.
/// Solid when nothing is seen beyond it. <paramref name="Normal"/> points to the side the eye is on.
/// </summary>
internal readonly record struct LayerWall(int XLeft, int XRight, Vector2 Normal, float Offset, bool Solid, int ViewId)
{
    public static LayerWall FromLine(int xLeft, int xRight, Vector2 a, Vector2 b, bool solid, int viewId)
    {
        Vector2 along = b - a;
        float length = along.Length();
        Vector2 normal = length > 0f ? new Vector2(-along.Y, along.X) / length : Vector2.Zero;
        float offset = -Vector2.Dot(normal, a);

        // the eye is at the origin
        return offset < 0f
            ? new LayerWall(xLeft, xRight, -normal, -offset, solid, viewId)
            : new LayerWall(xLeft, xRight, normal, offset, solid, viewId);
    }

    /// <summary>how far <paramref name="point"/> is to the eye's side of the line. Negative beyond it.</summary>
    public float DistanceInFront(Vector2 point) => Vector2.Dot(Normal, point) + Offset;
}

// AI Assisted
/// <summary>
/// the walls of every portal layer of a frame, so that sprites can be tested against them.
/// Within a layer every column belongs to at most one wall.
/// </summary>
internal sealed class LayerWalls
{
    // the view of a wall that hides the sprites of every view
    private const int NoView = -1;

    private readonly List<LayerWall> _walls = [];
    private readonly List<int> _layerEnds = [];

    public int LayerCount => _layerEnds.Count;

    /// <summary>the walls of all layers, nearest layer first</summary>
    public ReadOnlySpan<LayerWall> All => CollectionsMarshal.AsSpan(_walls);

    public ReadOnlySpan<LayerWall> this[int depth]
    {
        get
        {
            int start = depth == 0 ? 0 : _layerEnds[depth - 1];
            return CollectionsMarshal.AsSpan(_walls)[start.._layerEnds[depth]];
        }
    }

    /// <summary>adds the next layer</summary>
    public void AddLayer(List<LayerWall> walls)
    {
        _walls.AddRange(walls);
        _layerEnds.Add(_walls.Count);
    }

    /// <summary>
    /// adds solid walls over the columns outside <paramref name="strip"/> to those of the first layer, so that sprites are hidden there
    /// </summary>
    public static void CloseOutside(ColumnRange strip, int width, List<LayerWall> walls)
    {
        if (strip.From > 0)
        {
            walls.Add(new LayerWall(0, strip.From - 1, default, 0f, true, NoView));
        }

        if (strip.To < width)
        {
            walls.Add(new LayerWall(strip.To, width - 1, default, 0f, true, NoView));
        }
    }

    /// <summary>makes the wall of the last layer that starts at <paramref name="xLeft"/> solid, as nothing is drawn beyond it</summary>
    public void CloseInLastLayer(int xLeft)
    {
        int start = _layerEnds.Count > 1 ? _layerEnds[^2] : 0;

        foreach (ref LayerWall wall in CollectionsMarshal.AsSpan(_walls)[start..])
        {
            if (wall.XLeft == xLeft)
            {
                wall = wall with { Solid = true };
                return;
            }
        }
    }

    public void Clear()
    {
        _walls.Clear();
        _layerEnds.Clear();
    }
}
