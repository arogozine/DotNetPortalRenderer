using System.Numerics;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Snapshot;

namespace RenderingEngine.Rendering.Flats;

/// <summary>
/// Texels of a floor or ceiling, which are aligned to the map: sloped, mirrored, rotated, double size and wrapped by a mask.
/// The way from the view to the texture is affine, apart from the slope, so it is folded into one transform: few enough
/// vectors to stay in registers.
/// AI Assisted
/// </summary>
internal readonly struct FlatMapping
{
    private readonly Vector<int> _textureWidth;
    private readonly Vector<int> _textureHeightMask;
    private readonly Vector<int> _textureWidthMask;
    /// <summary>the eye's height over the plane</summary>
    private readonly Vector<float> _cameraPosition;
    // texels per map unit to the side of the eye and ahead of it, and the texel under the eye
    private readonly Vector<float> _uSide;
    private readonly Vector<float> _uAhead;
    private readonly Vector<float> _uEye;
    private readonly Vector<float> _vSide;
    private readonly Vector<float> _vAhead;
    private readonly Vector<float> _vEye;
    // a slope scales the point on the level plane by Distance / (side * Side + ahead * Ahead + Level)
    private readonly Vector<float> _slopeDistance;
    private readonly Vector<float> _slopeSide;
    private readonly Vector<float> _slopeAhead;
    private readonly Vector<float> _slopeLevel;
    private readonly bool _doubleSize;
    private readonly bool _sloped;

    /// <param name="mirror">textures are sampled in real map coordinates, so a mirrored view maps its coordinates back</param>
    /// <param name="rotation">turns the texture about Align; Stretch is for slopes, which measure texels along the slope</param>
    /// <param name="slope">the plane of a slope through Point, and the height of the floor or ceiling at its flat end</param>
    public FlatMapping(
        in Eye eye,
        float cameraPosition,
        float xOffset, float yOffset,
        int textureWidth, int textureHeightMask, int textureWidthMask,
        XyOpts xyOpts,
        MirrorInfo? mirror,
        (float Sin, float Cos, Vector2 Align, float Stretch)? rotation = null,
        (Vector3 Point, Vector3 Normal, float Height)? slope = null)
    {
        var side = new Vector2(eye.Sin, -eye.Cos);
        var ahead = new Vector2(eye.Cos, eye.Sin);
        var position = new Vector2(eye.X, eye.Y);

        if (mirror is not null)
        {
            Matrix3x2 back = mirror.InverseTransform;
            side = Vector2.TransformNormal(side, back);
            ahead = Vector2.TransformNormal(ahead, back);
            position = Vector2.Transform(position, back);
        }

        if (rotation is { } turn)
        {
            var uAxis = new Vector2(turn.Cos, -turn.Sin);
            Vector2 vAxis = new Vector2(turn.Sin, turn.Cos) * turn.Stretch;

            // before turning, as map coordinates are large next to a texel
            position -= turn.Align;

            side = new Vector2(Vector2.Dot(side, uAxis), Vector2.Dot(side, vAxis));
            ahead = new Vector2(Vector2.Dot(ahead, uAxis), Vector2.Dot(ahead, vAxis));
            position = new Vector2(Vector2.Dot(position, uAxis), Vector2.Dot(position, vAxis));
        }

        // offsets are texels, added in map units before rounding so panning keeps sub-texel precision
        _doubleSize = xyOpts.HasFlag(XyOpts.DoubleSize);
        position += new Vector2(xOffset, yOffset) * (_doubleSize ? 2f : 1f);

        _uSide = Vector.Create(side.X);
        _uAhead = Vector.Create(ahead.X);
        _uEye = Vector.Create(position.X);
        _vSide = Vector.Create(side.Y);
        _vAhead = Vector.Create(ahead.Y);
        _vEye = Vector.Create(position.Y);

        _textureWidth = Vector.Create(textureWidth);
        _textureHeightMask = Vector.Create(textureHeightMask);
        _textureWidthMask = Vector.Create(textureWidthMask);

        _sloped = slope is not null;

        if (slope is { } plane)
        {
            float height = plane.Height;

            // an eye at height zero over the plane would project everything onto one point
            if (cameraPosition == 0)
            {
                cameraPosition = -eye.Z;
                height = 0f;
            }

            _slopeDistance = Vector.Create(Vector3.Dot(plane.Normal, plane.Point - new Vector3(0f, 0f, eye.Z)));
            _slopeSide = Vector.Create(plane.Normal.X);
            _slopeAhead = Vector.Create(plane.Normal.Y);
            _slopeLevel = Vector.Create((height - eye.Z) * plane.Normal.Z);
        }
        else
        {
            // Texel does not read them
            Unsafe.SkipInit(out _slopeDistance);
            Unsafe.SkipInit(out _slopeSide);
            Unsafe.SkipInit(out _slopeAhead);
            Unsafe.SkipInit(out _slopeLevel);
        }

        _cameraPosition = Vector.Create(cameraPosition);
    }

    /// <summary>draws with the texels compiled for what this mapping does</summary>
    public unsafe void Draw<TPixel>(in PlaneSpans spans, float* rowDistances, uint* texturePtr, uint* screenPtr, int width)
        where TPixel : IDrawPixel
    {
        if (_sloped)
        {
            PlaneRasterizer<TPixel, Texels<Yes>, FlatMapping>.Draw(in this, in spans, rowDistances, texturePtr, screenPtr, width);
        }
        else
        {
            PlaneRasterizer<TPixel, Texels<No>, FlatMapping>.Draw(in this, in spans, rowDistances, texturePtr, screenPtr, width);
        }
    }

    private readonly struct Texels<TSlope> : IPlaneTexels<FlatMapping>
        where TSlope : IFlag
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector<int> Texel(in FlatMapping mapping, Vector<float> rowDistance, Vector<float> columnMultiplier)
        {
            Vector<float> ahead = mapping._cameraPosition * rowDistance;
            Vector<float> side = ahead * columnMultiplier;

            if (TSlope.IsOn)
            {
                Vector<float> scale = mapping._slopeDistance /
                    Vector.FusedMultiplyAdd(side, mapping._slopeSide, Vector.FusedMultiplyAdd(ahead, mapping._slopeAhead, mapping._slopeLevel));

                side *= scale;
                ahead *= scale;
            }

            // the eye is added last: map coordinates are large, and would take precision from the first product
            Vector<float> u = mapping._uEye + Vector.FusedMultiplyAdd(ahead, mapping._uAhead, side * mapping._uSide);
            Vector<float> v = mapping._vEye + Vector.FusedMultiplyAdd(ahead, mapping._vAhead, side * mapping._vSide);

            Vector<int> column = Vector.ConvertToInt32Native(u);
            Vector<int> row = Vector.ConvertToInt32Native(v);

            if (mapping._doubleSize)
            {
                row >>= 1;
                column >>= 1;
            }

            row &= mapping._textureHeightMask;
            column &= mapping._textureWidthMask;

            return row * mapping._textureWidth + column;
        }
    }
}
