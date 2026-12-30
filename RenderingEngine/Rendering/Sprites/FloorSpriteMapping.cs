using System.Numerics;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Snapshot;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Texels of a floor sprite, which are aligned to the sprite and clamped to its tile.
/// The way from the view to the tile is affine, so it is folded into one transform: few enough vectors to stay in registers.
/// AI Assisted
/// </summary>
internal readonly struct FloorSpriteMapping
{
    private readonly Vector<int> _textureWidth;
    private readonly Vector<int> _lastColumn;
    private readonly Vector<int> _lastRow;
    /// <summary>the eye's height over the sprite</summary>
    private readonly Vector<float> _cameraPosition;
    // texels per map unit to the side of the eye and ahead of it, and the texel under the eye
    private readonly Vector<float> _uSide;
    private readonly Vector<float> _uAhead;
    private readonly Vector<float> _uEye;
    private readonly Vector<float> _vSide;
    private readonly Vector<float> _vAhead;
    private readonly Vector<float> _vEye;

    /// <param name="origin">the corner of the tile's first texel</param>
    /// <param name="xScale">map units per texel</param>
    /// <param name="mirrorBack">the sprite lies in real map coordinates, so a mirrored view maps its coordinates back</param>
    public FloorSpriteMapping(
        in Eye eye,
        float cameraPosition,
        int textureWidth, int textureHeight,
        float spriteAngle,
        Vector2 origin,
        float xScale, float yScale,
        Matrix3x2? mirrorBack = null)
    {
        // before any vector is built: the native call is slow with the upper halves of the registers in use
        (float spriteSin, float spriteCos) = MathF.SinCos(spriteAngle);

        var side = new Vector2(eye.Sin, -eye.Cos);
        var ahead = new Vector2(eye.Cos, eye.Sin);
        var position = new Vector2(eye.X, eye.Y);

        if (mirrorBack is { } back)
        {
            side = Vector2.TransformNormal(side, back);
            ahead = Vector2.TransformNormal(ahead, back);
            position = Vector2.Transform(position, back);
        }

        // before scaling, as map coordinates are large next to a texel
        position -= origin;

        // u runs along the sprite's right and v down the tile, whose top points where the sprite faces
        Vector2 uAxis = new Vector2(spriteSin, spriteCos) / xScale;
        Vector2 vAxis = new Vector2(spriteCos, -spriteSin) / yScale;

        _uSide = Vector.Create(Vector2.Dot(side, uAxis));
        _uAhead = Vector.Create(Vector2.Dot(ahead, uAxis));
        _uEye = Vector.Create(Vector2.Dot(position, uAxis));
        _vSide = Vector.Create(Vector2.Dot(side, vAxis));
        _vAhead = Vector.Create(Vector2.Dot(ahead, vAxis));
        _vEye = Vector.Create(Vector2.Dot(position, vAxis));

        _textureWidth = Vector.Create(textureWidth);
        _lastColumn = Vector.Create(textureWidth - 1);
        _lastRow = Vector.Create(textureHeight - 1);
        _cameraPosition = Vector.Create(cameraPosition);
    }

    public unsafe void Draw<TPixel>(in PlaneSpans spans, float* rowDistances, uint* texturePtr, uint* screenPtr, int width)
        where TPixel : IDrawPixel
    {
        PlaneRasterizer<TPixel, Texels, FloorSpriteMapping>.Draw(in this, in spans, rowDistances, texturePtr, screenPtr, width);
    }

    private readonly struct Texels : IPlaneTexels<FloorSpriteMapping>
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector<int> Texel(in FloorSpriteMapping mapping, Vector<float> rowDistance, Vector<float> columnMultiplier)
        {
            Vector<float> ahead = mapping._cameraPosition * rowDistance;
            Vector<float> side = ahead * columnMultiplier;

            Vector<float> u = Vector.FusedMultiplyAdd(side, mapping._uSide, Vector.FusedMultiplyAdd(ahead, mapping._uAhead, mapping._uEye));
            Vector<float> v = Vector.FusedMultiplyAdd(side, mapping._vSide, Vector.FusedMultiplyAdd(ahead, mapping._vAhead, mapping._vEye));

            // clamped, not wrapped: tiles of any size, and rounding at an edge stays on that edge
            Vector<int> column = Vector.ClampNative(Vector.ConvertToInt32Native(u), Vector<int>.Zero, mapping._lastColumn);
            Vector<int> row = Vector.ClampNative(Vector.ConvertToInt32Native(v), Vector<int>.Zero, mapping._lastRow);

            return row * mapping._textureWidth + column;
        }
    }
}
