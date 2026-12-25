using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// finds what every portal layer sees of each sprite, going by the side of the walls the sprite is on.
/// An upright sprite's column belongs to one layer: the first whose wall the sprite is not behind.
/// A floor sprite's column is split between the layers, at the rows where it crosses their walls.
/// Also tells how many layers each column is open through, which is all a transparent wall needs.
/// AI Assisted.
/// </summary>
internal sealed class SpriteClipper
{
    public const int Hidden = -1;

    // how far behind a wall's line a sprite may be and still lie on it, in map units.
    // Maps place some wall sprites slightly inside their wall, upright sprites only need room for rounding.
    private const float WallSpriteSlack = 0.5f;
    private const float RoundingSlack = 0.01f;

    private readonly int _width;
    private readonly int _height;
    private readonly SpriteFrameBuffer _frames;

    private float _yaw;

    // the wall of each column of each layer, as an index into the layer. -1 where there is none.
    private int[] _wallOfColumn = [];
    // upright sprites: the layer of each column. Floor sprites: for each layer, the top and then the bottom row of each column.
    private int[] _columns = [];
    private int _used;

    // the depth each column of a floor sprite has been given to the layers up to
    private readonly float[] _reached;

    private readonly int[] _columnReach;

    private readonly HashSet<int> _ancestorViews = [];

    public SpriteClipper(int width, int height, SpriteFrameBuffer frames)
    {
        _width = width;
        _height = height;
        _frames = frames;
        _reached = new float[width];
        _columnReach = new int[width];
    }

    /// <summary>the deepest layer each column of the screen is seen into</summary>
    public ReadOnlySpan<int> ColumnReach => _columnReach;

    /// <summary>upright sprites: the layer of each column, from the left edge. <see cref="Hidden"/> where it is not seen.</summary>
    public ReadOnlySpan<int> ColumnLayers(RenderableSprite sprite)
    {
        ref SpriteFrame frame = ref _frames.For(sprite);
        return _columns.AsSpan(frame.LayerStart, frame.XRight - frame.XLeft + 1);
    }

    /// <summary>
    /// floor sprites: the rows of each column, from the left edge, that <paramref name="layer"/> draws.
    /// Only the layers from <see cref="SpriteFrame.NearLayer"/> to <see cref="SpriteFrame.FarLayer"/> can be asked for.
    /// </summary>
    public void FloorRows(RenderableFloorSprite sprite, int layer, out ReadOnlySpan<int> tops, out ReadOnlySpan<int> bottoms)
    {
        ref SpriteFrame frame = ref _frames.For(sprite);
        int count = frame.XRight - frame.XLeft + 1;
        int start = frame.LayerStart + (layer * count * 2);

        tops = _columns.AsSpan(start, count);
        bottoms = _columns.AsSpan(start + count, count);
    }

    public void BeginFrame(LayerWalls layers, float yaw)
    {
        _used = 0;
        _yaw = yaw;

        int length = layers.LayerCount * _width;

        if (_wallOfColumn.Length < length)
        {
            _wallOfColumn = new int[length * 2];
        }

        _wallOfColumn.AsSpan(0, length).Fill(-1);
        _columnReach.AsSpan().Clear();

        for (int depth = 0; depth < layers.LayerCount; depth++)
        {
            ReadOnlySpan<LayerWall> walls = layers[depth];
            Span<int> columns = _wallOfColumn.AsSpan(depth * _width, _width);

            for (int i = 0; i < walls.Length; i++)
            {
                LayerWall wall = walls[i];
                columns[wall.XLeft..(wall.XRight + 1)].Fill(i);

                if (wall.Solid)
                {
                    continue;
                }

                for (int x = wall.XLeft; x <= wall.XRight; x++)
                {
                    if (_columnReach[x] == depth)
                    {
                        _columnReach[x] = depth + 1;
                    }
                }
            }
        }
    }

    /// <param name="sprites">the sprites of one view</param>
    /// <param name="layers">the walls given to <see cref="BeginFrame"/></param>
    /// <param name="view">the mirrored view the sprites are copies for, null for the sprites themselves</param>
    public void Clip(ReadOnlySpan<RenderableSprite> sprites, LayerWalls layers, MirrorView? view)
    {
        _ancestorViews.Clear();

        if (view is not null)
        {
            // the views on the way to this one, starting with the real one
            _ = _ancestorViews.Add(0);

            for (MirrorView? parent = view.Parent; parent is not null; parent = parent.Parent)
            {
                _ = _ancestorViews.Add(parent.Id);
            }
        }

        int viewId = view?.Id ?? 0;

        foreach (RenderableSprite sprite in sprites)
        {
            ref SpriteFrame frame = ref _frames.For(sprite);
            frame.NearLayer = int.MaxValue;
            frame.FarLayer = Hidden;

            if (sprite is RenderableFloorSprite)
            {
                ClipFloor(ref frame, layers, viewId);
            }
            else
            {
                ClipUpright(ref frame, layers, viewId, sprite is RenderableWallSprite ? WallSpriteSlack : RoundingSlack);
            }
        }
    }

    private void ClipUpright(ref SpriteFrame frame, LayerWalls layers, int viewId, float slack)
    {
        int count = frame.XRight - frame.XLeft + 1;

        frame.LayerStart = _used;
        Span<int> columnLayers = Allocate(count);

        float cameraWidthIncr = 2.0f / _width * EngineConstants.CameraPlaneX;
        float cameraRay = -EngineConstants.CameraPlaneX + cameraWidthIncr * frame.XLeft;

        Vector2 start = frame.R1;
        Vector2 along = frame.R2 - start;
        float startCross = (along.X * start.Y) - (along.Y * start.X);

        for (int i = 0; i < count; i++, cameraRay += cameraWidthIncr)
        {
            // where the column's ray meets the sprite
            float denominator = along.X - (along.Y * cameraRay);
            float depth = denominator != 0f ? startCross / denominator : start.Y;

            int layer = FindLayer(layers, frame.XLeft + i, new Vector2(depth * cameraRay, depth), viewId, slack);
            columnLayers[i] = layer;

            if (layer != Hidden)
            {
                frame.NearLayer = Math.Min(frame.NearLayer, layer);
                frame.FarLayer = Math.Max(frame.FarLayer, layer);
            }
        }
    }

    private void ClipFloor(ref SpriteFrame frame, LayerWalls layers, int viewId)
    {
        int count = frame.XRight - frame.XLeft + 1;
        float yFloor = frame.Bottom;

        frame.LayerStart = _used;

        Span<float> reached = _reached.AsSpan(0, count);
        reached.Clear();

        float cameraWidthIncr = 2.0f / _width * EngineConstants.CameraPlaneX;
        int open = count;

        for (int depth = 0; depth < layers.LayerCount && open > 0; depth++)
        {
            Span<int> rows = Allocate(count * 2);
            Span<int> tops = rows[..count];
            Span<int> bottoms = rows[count..];

            float cameraRay = -EngineConstants.CameraPlaneX + cameraWidthIncr * frame.XLeft;

            for (int i = 0; i < count; i++, cameraRay += cameraWidthIncr)
            {
                float near = reached[i];
                float far = near;

                if (near != float.PositiveInfinity)
                {
                    float next = Reach(layers, depth, frame.XLeft + i, cameraRay, viewId, near, ref far);
                    reached[i] = next;

                    if (next == float.PositiveInfinity)
                    {
                        open--;
                    }
                }

                if (far <= near)
                {
                    tops[i] = 0;
                    bottoms[i] = 0;
                    continue;
                }

                int nearRow = Row(near, yFloor);
                int farRow = Row(far, yFloor);

                tops[i] = Math.Min(nearRow, farRow);
                bottoms[i] = Math.Max(nearRow, farRow);

                if (far >= frame.DistanceMin && near <= frame.DistanceMax)
                {
                    frame.NearLayer = Math.Min(frame.NearLayer, depth);
                    frame.FarLayer = depth;
                }
            }
        }
    }

    /// <summary>
    /// follows one column of the floor through a layer. <paramref name="far"/> becomes the depth the layer draws it up to,
    /// and the result is the depth the layers after it start from, infinity when nothing is left for them.
    /// </summary>
    private float Reach(LayerWalls layers, int depth, int x, float cameraRay, int viewId, float near, ref float far)
    {
        int index = _wallOfColumn[(depth * _width) + x];

        // no wall there to hide it
        if (index < 0)
        {
            far = float.PositiveInfinity;
            return far;
        }

        LayerWall wall = layers[depth][index];
        bool sameView = wall.ViewId == viewId;

        // a mirrored copy is past the walls in front of its mirror. Anything else is another space.
        if (!sameView && !_ancestorViews.Contains(wall.ViewId))
        {
            return float.PositiveInfinity;
        }

        float towards = (wall.Normal.X * cameraRay) + wall.Normal.Y;
        float crossing = towards < 0f ? (wall.Offset + RoundingSlack) / -towards : float.PositiveInfinity;
        crossing = MathF.Max(near, crossing);

        if (sameView)
        {
            far = crossing;
        }

        return wall.Solid ? float.PositiveInfinity : crossing;
    }

    // the screen row of the floor at a depth, rounded like the rows of the floor sprite's outline
    private int Row(float depth, float yFloor)
    {
        float y = (_height / 2f) - (((yFloor / depth) - _yaw) * _height);
        return float.ConvertToIntegerNative<int>(Math.Clamp(y, 0f, _height));
    }

    private Span<int> Allocate(int count)
    {
        if (_columns.Length < _used + count)
        {
            Array.Resize(ref _columns, (_used + count) * 2);
        }

        Span<int> columns = _columns.AsSpan(_used, count);
        _used += count;

        return columns;
    }

    private int FindLayer(LayerWalls layers, int x, Vector2 point, int viewId, float slack)
    {
        for (int depth = 0; depth < layers.LayerCount; depth++)
        {
            int index = _wallOfColumn[(depth * _width) + x];

            // no wall there to hide it
            if (index < 0)
            {
                return depth;
            }

            LayerWall wall = layers[depth][index];

            if (wall.ViewId == viewId)
            {
                if (wall.DistanceInFront(point) >= -slack)
                {
                    return depth;
                }
            }
            // a mirrored copy is past the walls in front of its mirror. Anything else is another space.
            else if (!_ancestorViews.Contains(wall.ViewId))
            {
                return Hidden;
            }

            if (wall.Solid)
            {
                return Hidden;
            }
        }

        return Hidden;
    }
}
