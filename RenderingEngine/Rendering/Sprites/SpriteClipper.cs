using Tooling;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// finds what every portal layer sees of each sprite, going by the side of the walls the sprite is on.
/// An upright sprite's column belongs to one layer: the first whose wall the sprite is not behind.
/// A floor sprite's column is split between the layers, at the rows where it crosses their walls.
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
    private readonly ColumnRange _strip;
    private readonly SpriteFrameBuffer _frames;

    private float _yaw;
    private LayerWalls _layers = null!;
    // the view whose sprites are being clipped
    private int _viewId;

    // the wall of each column of each layer, as an index into the walls of all layers. -1 where there is none.
    private int[] _wallOfColumn = [];
    // upright sprites: the layer of each column. Floor sprites: for each layer, the top and then the bottom row of each column.
    private int[] _clipData = [];
    private int _used;

    // for each column of a floor sprite, the depth up to which the floor has been handed to layers
    private readonly float[] _reached;

    private readonly int[] _ancestorViews = new int[EngineConstants.MaxMirrorReflections + 1];
    private int _ancestorCount;

    public SpriteClipper(FrameResources resources)
    {
        _width = resources.PixelWidth;
        _height = resources.PixelHeight;
        _strip = resources.Strip;
        _frames = resources.SpriteFrames;
        _reached = new float[_width];
    }

    /// <summary>upright sprites: the layer of each column, from the left edge. <see cref="Hidden"/> where it is not seen.</summary>
    public ReadOnlySpan<int> ColumnLayers(SpriteInstance sprite)
    {
        ref readonly SpriteFrame frame = ref _frames.For(sprite);
        return _clipData.AsSpan(frame.LayerStart, frame.XRight - frame.XLeft + 1);
    }

    /// <summary>
    /// floor sprites: the rows of each column, from the left edge, that <paramref name="layer"/> draws.
    /// Only the layers from <see cref="SpriteFrame.NearLayer"/> to <see cref="SpriteFrame.FarLayer"/> can be asked for.
    /// </summary>
    public void FloorRows(SpriteInstance sprite, int layer, out ReadOnlySpan<int> tops, out ReadOnlySpan<int> bottoms)
    {
        ref readonly SpriteFrame frame = ref _frames.For(sprite);
        int count = frame.XRight - frame.XLeft + 1;
        int start = frame.LayerStart + (layer * count * 2);

        tops = _clipData.AsSpan(start, count);
        bottoms = _clipData.AsSpan(start + count, count);
    }

    public void BeginFrame(LayerWalls layers, float yaw)
    {
        _used = 0;
        _yaw = yaw;
        _layers = layers;

        int length = layers.LayerCount * _width;

        Array.EnsureCapacityUnclearedSpan(ref _wallOfColumn, length).Fill(-1);

        int layerStart = 0;

        for (int depth = 0; depth < layers.LayerCount; depth++)
        {
            ReadOnlySpan<LayerWall> walls = layers[depth];
            Span<int> columns = _wallOfColumn.AsSpan(depth * _width, _width);

            for (int i = 0; i < walls.Length; i++)
            {
                ref readonly LayerWall wall = ref walls[i];
                columns[wall.XLeft..(wall.XRight + 1)].Fill(layerStart + i);
            }

            layerStart += walls.Length;
        }
    }

    /// <summary>sets whose sprites the following calls to <see cref="Clip"/> are</summary>
    /// <param name="view">the mirrored view the sprites are copies for, null for the sprites themselves</param>
    public void BeginView(MirrorView? view)
    {
        _viewId = view?.Id ?? 0;
        _ancestorCount = 0;

        if (view is not null)
        {
            // the views on the way to this one, starting with the real one
            _ancestorViews[_ancestorCount++] = 0;

            for (MirrorView? parent = view.Parent; parent is not null; parent = parent.Parent)
            {
                _ancestorViews[_ancestorCount++] = parent.Id;
            }
        }
    }

    /// <summary>finds what each layer sees of a projected sprite. False when no layer sees any of it.</summary>
    public bool Clip(SpriteInstance sprite)
    {
        ref SpriteFrame frame = ref _frames.For(sprite);
        frame.NearLayer = int.MaxValue;
        frame.FarLayer = Hidden;

        ReadOnlySpan<LayerWall> walls = _layers.All;

        if (frame.Sprite is MapFloorSprite)
        {
            ClipFloor(ref frame, walls, _layers.LayerCount, _viewId);
        }
        else
        {
            ClipUpright(ref frame, walls, _layers.LayerCount, _viewId, frame.Sprite is MapWallSprite ? WallSpriteSlack : RoundingSlack);
        }

        return frame.FarLayer != Hidden;
    }

    private void ClipUpright(ref SpriteFrame frame, scoped ReadOnlySpan<LayerWall> walls, int layerCount, int viewId, float slack)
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

            int x = frame.XLeft + i;
            int layer = _strip.Contains(x)
                ? FindLayer(walls, layerCount, x, new Vector2(depth * cameraRay, depth), viewId, slack)
                : Hidden;
            columnLayers[i] = layer;

            if (layer != Hidden)
            {
                frame.NearLayer = Math.Min(frame.NearLayer, layer);
                frame.FarLayer = Math.Max(frame.FarLayer, layer);
            }
        }
    }

    private void ClipFloor(ref SpriteFrame frame, scoped ReadOnlySpan<LayerWall> walls, int layerCount, int viewId)
    {
        int count = frame.XRight - frame.XLeft + 1;
        float yFloor = frame.Bottom;

        frame.LayerStart = _used;

        // nothing is left to hand out for the columns outside the strip
        Span<float> reached = _reached.AsSpan(0, count);
        reached.Fill(float.PositiveInfinity);

        int inStripFrom = Math.Max(frame.XLeft, _strip.From) - frame.XLeft;
        int open = Math.Max(Math.Min(frame.XRight + 1, _strip.To) - frame.XLeft - inStripFrom, 0);

        if (open > 0)
        {
            reached.Slice(inStripFrom, open).Clear();
        }

        float cameraWidthIncr = 2.0f / _width * EngineConstants.CameraPlaneX;

        for (int depth = 0; depth < layerCount && open > 0; depth++)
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
                    float next = Reach(walls, depth, frame.XLeft + i, cameraRay, viewId, near, ref far);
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
    private float Reach(scoped ReadOnlySpan<LayerWall> walls, int depth, int x, float cameraRay, int viewId, float near, ref float far)
    {
        int index = _wallOfColumn[(depth * _width) + x];

        // no wall there to hide it
        if (index < 0)
        {
            far = float.PositiveInfinity;
            return far;
        }

        ref readonly LayerWall wall = ref walls[index];
        bool sameView = wall.ViewId == viewId;

        // a mirrored copy is past the walls in front of its mirror. Anything else is another space.
        if (!sameView && !IsAncestor(wall.ViewId))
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

    private bool IsAncestor(int viewId) => _ancestorViews.AsSpan(0, _ancestorCount).Contains(viewId);

    // the screen row of the floor at a depth, rounded like the rows of the floor sprite's outline
    private int Row(float depth, float yFloor)
    {
        float y = (_height / 2f) - (((yFloor / depth) - _yaw) * _height);
        return float.ConvertToIntegerNative<int>(Math.Clamp(y, 0f, _height));
    }

    private Span<int> Allocate(int count)
    {
        Span<int> data = Array.EnsureCapacityUnclearedSpan(ref _clipData, _used + count)[_used..];
        _used += count;

        return data;
    }

    private int FindLayer(scoped ReadOnlySpan<LayerWall> walls, int layerCount, int x, Vector2 point, int viewId, float slack)
    {
        for (int depth = 0; depth < layerCount; depth++)
        {
            int index = _wallOfColumn[(depth * _width) + x];

            // no wall there to hide it
            if (index < 0)
            {
                return depth;
            }

            ref readonly LayerWall wall = ref walls[index];

            if (wall.ViewId == viewId)
            {
                if (wall.DistanceInFront(point) >= -slack)
                {
                    return depth;
                }
            }
            // a mirrored copy is past the walls in front of its mirror. Anything else is another space.
            else if (!IsAncestor(wall.ViewId))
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
