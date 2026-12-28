using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Pixels;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Texels of a floor sprite, which are aligned to the sprite and clamped to its tile.
/// AI Assisted
/// </summary>
internal readonly struct FloorSpriteMapping
{
    private readonly Vector<int> _textureWidth;
    private readonly Vector<int> _lastColumn;
    private readonly Vector<int> _lastRow;
    /// <summary>the eye's height over the sprite</summary>
    private readonly Vector<float> _cameraPosition;
    private readonly Vector<float> _spriteSin;
    private readonly Vector<float> _spriteCos;
    private readonly Vector<float> _originX;
    private readonly Vector<float> _originY;
    private readonly Vector<float> _xScale;
    private readonly Vector<float> _yScale;
    private readonly Vector<float> _sin;
    private readonly Vector<float> _cos;
    private readonly Vector<float> _x;
    private readonly Vector<float> _y;
    // the sprite lies in real map coordinates, so a mirrored view maps its coordinates back
    private readonly Vector<float> _backM11;
    private readonly Vector<float> _backM12;
    private readonly Vector<float> _backM21;
    private readonly Vector<float> _backM22;
    private readonly Vector<float> _backM31;
    private readonly Vector<float> _backM32;
    private readonly bool _mirrored;

    /// <param name="origin">the corner of the tile's first texel</param>
    /// <param name="xScale">map units per texel</param>
    public FloorSpriteMapping(
        in EyeVectors eye,
        float cameraPosition,
        int textureWidth, int textureHeight,
        float spriteAngle,
        Vector2 origin,
        float xScale, float yScale,
        Matrix3x2? mirrorBack = null)
    {
        // before any vector is built: the native call is slow with the upper halves of the registers in use
        (float sin, float cos) = MathF.SinCos(spriteAngle);

        _textureWidth = Vector.Create(textureWidth);
        _lastColumn = Vector.Create(textureWidth - 1);
        _lastRow = Vector.Create(textureHeight - 1);
        _cameraPosition = Vector.Create(cameraPosition);

        _spriteSin = Vector.Create(sin);
        _spriteCos = Vector.Create(cos);
        _originX = Vector.Create(origin.X);
        _originY = Vector.Create(origin.Y);
        _xScale = Vector.Create(1f / xScale);
        _yScale = Vector.Create(1f / yScale);

        _sin = eye.Sin;
        _cos = eye.Cos;
        _x = eye.X;
        _y = eye.Y;

        _mirrored = mirrorBack is not null;

        if (mirrorBack is { } back)
        {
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
    }

    /// <summary>draws with the texels compiled for what this mapping does</summary>
    public unsafe void Draw<TPixel>(in PlaneSpans spans, float* rowDistances, uint* texturePtr, uint* screenPtr, int width)
        where TPixel : IDrawPixel
    {
        if (_mirrored)
        {
            PlaneRasterizer<TPixel, Texels<Yes>, FloorSpriteMapping>.Draw(in this, in spans, rowDistances, texturePtr, screenPtr, width);
        }
        else
        {
            PlaneRasterizer<TPixel, Texels<No>, FloorSpriteMapping>.Draw(in this, in spans, rowDistances, texturePtr, screenPtr, width);
        }
    }

    private readonly struct Texels<TMirror> : IPlaneTexels<FloorSpriteMapping>
        where TMirror : IFlag
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector<int> Texel(in FloorSpriteMapping mapping, Vector<float> rowDistance, Vector<float> columnMultiplier)
        {
            Vector<float> yMapPos = mapping._cameraPosition * rowDistance;
            Vector<float> xMapPos = yMapPos * columnMultiplier;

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

            xMapPos -= mapping._originX;
            yMapPos -= mapping._originY;

            // u runs along the sprite's right and v down the tile, whose top points where the sprite faces
            Vector<float> u = Vector.FusedMultiplyAdd(xMapPos, mapping._spriteSin, yMapPos * mapping._spriteCos);
            Vector<float> v = Vector.FusedMultiplyAdd(xMapPos, mapping._spriteCos, -yMapPos * mapping._spriteSin);

            // clamped, not wrapped: tiles of any size, and rounding at an edge stays on that edge
            Vector<int> column = Vector.ClampNative(Vector.ConvertToInt32Native(u * mapping._xScale), Vector<int>.Zero, mapping._lastColumn);
            Vector<int> row = Vector.ClampNative(Vector.ConvertToInt32Native(v * mapping._yScale), Vector<int>.Zero, mapping._lastRow);

            return row * mapping._textureWidth + column;
        }
    }
}
