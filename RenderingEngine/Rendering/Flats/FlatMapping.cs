using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering.Flats;

/// <summary>
/// Texels of a floor or ceiling, which are aligned to the map: sloped, mirrored, rotated, double size and wrapped by a mask.
/// AI Assisted
/// </summary>
internal readonly struct FlatMapping
{
    private readonly Vector<int> _textureWidth;
    private readonly Vector<int> _textureHeightMask;
    private readonly Vector<int> _textureWidthMask;
    // offsets are texels, added in map units before rounding so panning keeps sub-texel precision
    private readonly Vector<float> _xOffset;
    private readonly Vector<float> _yOffset;
    /// <summary>the eye's height over the plane</summary>
    private readonly Vector<float> _cameraPosition;
    private readonly Vector<float> _sin;
    private readonly Vector<float> _cos;
    private readonly Vector<float> _x;
    private readonly Vector<float> _y;
    private readonly Vector<float> _z;
    // textures are sampled in real map coordinates, so a mirrored view maps its coordinates back
    private readonly Vector<float> _backM11;
    private readonly Vector<float> _backM12;
    private readonly Vector<float> _backM21;
    private readonly Vector<float> _backM22;
    private readonly Vector<float> _backM31;
    private readonly Vector<float> _backM32;
    private readonly Vector<float> _rotationSin;
    private readonly Vector<float> _rotationCos;
    private readonly Vector<float> _alignX;
    private readonly Vector<float> _alignY;
    private readonly Vector<float> _rotatedStretch;
    // the plane of a slope
    private readonly Vector<float> _nX;
    private readonly Vector<float> _nY;
    private readonly Vector<float> _nZ;
    private readonly Vector<float> _pX;
    private readonly Vector<float> _pY;
    private readonly Vector<float> _pZ;
    private readonly Vector<float> _directionZ;
    private readonly bool _doubleSize;
    private readonly bool _mirrored;
    private readonly bool _rotated;
    private readonly bool _sloped;

    /// <param name="rotation">turns the texture about Align; Stretch is for slopes, which measure texels along the slope</param>
    /// <param name="slope">the plane of a slope through Point, and the height of the floor or ceiling at its flat end</param>
    public FlatMapping(
        in EyeVectors eye,
        float cameraPosition,
        float xOffset, float yOffset,
        int textureWidth, int textureHeightMask, int textureWidthMask,
        XyOpts xyOpts,
        MirrorInfo? mirror,
        (float Sin, float Cos, Vector2 Align, float Stretch)? rotation = null,
        (Vector3 Point, Vector3 Normal, float Height)? slope = null)
    {
        _textureWidth = Vector.Create(textureWidth);
        _textureHeightMask = Vector.Create(textureHeightMask);
        _textureWidthMask = Vector.Create(textureWidthMask);

        _doubleSize = xyOpts.HasFlag(XyOpts.DoubleSize);
        float texelSize = _doubleSize ? 2f : 1f;
        _xOffset = Vector.Create(xOffset * texelSize);
        _yOffset = Vector.Create(yOffset * texelSize);

        _cameraPosition = Vector.Create(cameraPosition);
        _sin = eye.Sin;
        _cos = eye.Cos;
        _x = eye.X;
        _y = eye.Y;
        _z = eye.Z;

        // only what Texel will read is built, the rest stays uninitialised
        _mirrored = mirror is not null;

        if (mirror is not null)
        {
            Matrix3x2 back = mirror.InverseTransform;
            _backM11 = Vector.Create(back.M11);
            _backM12 = Vector.Create(back.M12);
            _backM21 = Vector.Create(back.M21);
            _backM22 = Vector.Create(back.M22);
            _backM31 = Vector.Create(back.M31);
            _backM32 = Vector.Create(back.M32);
        }
        else
        {
            Unsafe.SkipInit(out _backM11);
            Unsafe.SkipInit(out _backM12);
            Unsafe.SkipInit(out _backM21);
            Unsafe.SkipInit(out _backM22);
            Unsafe.SkipInit(out _backM31);
            Unsafe.SkipInit(out _backM32);
        }

        _rotated = rotation is not null;

        if (rotation is { } turn)
        {
            _rotationSin = Vector.Create(turn.Sin);
            _rotationCos = Vector.Create(turn.Cos);
            _alignX = Vector.Create(turn.Align.X);
            _alignY = Vector.Create(turn.Align.Y);
            _rotatedStretch = Vector.Create(turn.Stretch);
        }
        else
        {
            Unsafe.SkipInit(out _rotationSin);
            Unsafe.SkipInit(out _rotationCos);
            Unsafe.SkipInit(out _alignX);
            Unsafe.SkipInit(out _alignY);
            Unsafe.SkipInit(out _rotatedStretch);
        }

        _sloped = slope is not null;

        if (slope is { } plane)
        {
            _nX = Vector.Create(plane.Normal.X);
            _nY = Vector.Create(plane.Normal.Y);
            _nZ = Vector.Create(plane.Normal.Z);
            _pX = Vector.Create(plane.Point.X);
            _pY = Vector.Create(plane.Point.Y);
            _pZ = Vector.Create(plane.Point.Z);

            // an eye at height zero over the plane would project everything onto one point
            if (cameraPosition == 0)
            {
                _directionZ = _z;
                _cameraPosition = -_z;
            }
            else
            {
                _directionZ = _z - Vector.Create(plane.Height);
            }
        }
        else
        {
            Unsafe.SkipInit(out _nX);
            Unsafe.SkipInit(out _nY);
            Unsafe.SkipInit(out _nZ);
            Unsafe.SkipInit(out _pX);
            Unsafe.SkipInit(out _pY);
            Unsafe.SkipInit(out _pZ);
            Unsafe.SkipInit(out _directionZ);
        }
    }

    /// <summary>draws with the texels compiled for what this mapping does</summary>
    public unsafe void Draw<TPixel>(in PlaneSpans spans, float* rowDistances, uint* texturePtr, uint* screenPtr, int width)
        where TPixel : IDrawPixel
    {
        if (_sloped)
        {
            DrawSloped<TPixel, Yes>(in spans, rowDistances, texturePtr, screenPtr, width);
        }
        else
        {
            DrawSloped<TPixel, No>(in spans, rowDistances, texturePtr, screenPtr, width);
        }
    }

    private unsafe void DrawSloped<TPixel, TSlope>(in PlaneSpans spans, float* rowDistances, uint* texturePtr, uint* screenPtr, int width)
        where TPixel : IDrawPixel
        where TSlope : IFlag
    {
        if (_mirrored)
        {
            DrawMirrored<TPixel, TSlope, Yes>(in spans, rowDistances, texturePtr, screenPtr, width);
        }
        else
        {
            DrawMirrored<TPixel, TSlope, No>(in spans, rowDistances, texturePtr, screenPtr, width);
        }
    }

    private unsafe void DrawMirrored<TPixel, TSlope, TMirror>(in PlaneSpans spans, float* rowDistances, uint* texturePtr, uint* screenPtr, int width)
        where TPixel : IDrawPixel
        where TSlope : IFlag
        where TMirror : IFlag
    {
        if (_rotated)
        {
            PlaneRasterizer<TPixel, Texels<TSlope, TMirror, Yes>, FlatMapping>.Draw(in this, in spans, rowDistances, texturePtr, screenPtr, width);
        }
        else
        {
            PlaneRasterizer<TPixel, Texels<TSlope, TMirror, No>, FlatMapping>.Draw(in this, in spans, rowDistances, texturePtr, screenPtr, width);
        }
    }

    private readonly struct Texels<TSlope, TMirror, TRotation> : IPlaneTexels<FlatMapping>
        where TSlope : IFlag
        where TMirror : IFlag
        where TRotation : IFlag
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector<int> Texel(in FlatMapping mapping, Vector<float> rowDistance, Vector<float> columnMultiplier)
        {
            Vector<float> yMapPos = mapping._cameraPosition * rowDistance;
            Vector<float> xMapPos = yMapPos * columnMultiplier;

            if (TSlope.IsOn)
            {
                // direction vector
                Vector<float> dir_x = -xMapPos;
                Vector<float> dir_y = -yMapPos;

                // Vectorized intersection for the whole vector lane
                SlopeMath.FindIntersectionVectorZero(mapping._nX, mapping._nY, mapping._nZ, mapping._pX, mapping._pY, mapping._pZ,
                    mapping._z, dir_x, dir_y, mapping._directionZ,
                    out xMapPos, out yMapPos);
            }

            (xMapPos, yMapPos) = VectorGeometry.RotateVertexBack(xMapPos, yMapPos, mapping._sin, mapping._cos, mapping._x, mapping._y);

            if (TMirror.IsOn)
            {
                Vector<float> realX = Vector.FusedMultiplyAdd(yMapPos, mapping._backM21,
                    Vector.FusedMultiplyAdd(xMapPos, mapping._backM11, mapping._backM31));
                Vector<float> realY = Vector.FusedMultiplyAdd(yMapPos, mapping._backM22,
                    Vector.FusedMultiplyAdd(xMapPos, mapping._backM12, mapping._backM32));

                xMapPos = realX;
                yMapPos = realY;
            }

            if (TRotation.IsOn)
            {
                xMapPos -= mapping._alignX;
                yMapPos -= mapping._alignY;

                Vector<float> xMapPosSR = Vector.FusedMultiplyAdd(xMapPos, mapping._rotationCos, -yMapPos * mapping._rotationSin);
                Vector<float> yMapPosSR = Vector.FusedMultiplyAdd(xMapPos, mapping._rotationSin, yMapPos * mapping._rotationCos);

                xMapPos = xMapPosSR;
                yMapPos = yMapPosSR * mapping._rotatedStretch;
            }

            Vector<int> row = Vector.ConvertToInt32Native(yMapPos + mapping._yOffset);
            Vector<int> column = Vector.ConvertToInt32Native(xMapPos + mapping._xOffset);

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
