using System.Numerics;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering.Flats;

/// <summary>
/// The floor or ceiling of a sector as one view draws it.
/// AI Assisted
/// </summary>
internal readonly unsafe struct PlaneSurface
{
    public readonly bool IsFloor;
    /// <summary>over the eye, negative below it</summary>
    public readonly float Height;
    public readonly GameTextureInfo Texture;
    public readonly short Shade;
    /// <summary>flips and swaps, applied to the texels</summary>
    public readonly TextureTransform Transform;
    /// <summary>what of the texture options is left to apply while drawing</summary>
    public readonly XyOpts Options;
    public readonly float XOffset;
    public readonly float YOffset;
    public readonly int TextureWidth;
    public readonly int TextureHeightMask;
    public readonly int TextureWidthMask;
    public readonly bool Sloped;
    public readonly (float Sin, float Cos, Vector2 Align, float Stretch)? Rotation;
    /// <summary>the wall's edge against the plane, per screen column</summary>
    public readonly int* WallRowsPtr;
    /// <summary>what a column's status needs for the plane to be drawn in it</summary>
    public readonly RenderColumnStatus Renderable;

    private PlaneSurface(
        GameRules rules,
        MapSector sector,
        bool isFloor,
        float height,
        GameTextureInfo texture,
        short shade,
        bool sloped,
        float? slope,
        float? rotation,
        int* wallRowsPtr)
    {
        IsFloor = isFloor;
        Height = height;
        Texture = texture;
        Shade = shade;
        Sloped = sloped;
        WallRowsPtr = wallRowsPtr;
        Renderable = RenderColumnStatus.Calculated | (isFloor ? RenderColumnStatus.CanRenderFloor : RenderColumnStatus.CanRenderCeiling);

        TextureWidth = texture.Width;
        TextureHeightMask = texture.Height - 1;
        TextureWidthMask = texture.Width - 1;

        (XOffset, YOffset, XyOpts options) = rules.DetermineOffsets(texture);

        Transform = TextureTransform.Normal;

        if (options.HasFlag(XyOpts.FlipX))
        {
            Transform |= TextureTransform.FlippedX;
            options ^= XyOpts.FlipX;
        }

        if (options.HasFlag(XyOpts.FlipY))
        {
            Transform |= TextureTransform.FlippedY;
            options ^= XyOpts.FlipY;
        }

        if (options.HasFlag(XyOpts.SwapXY))
        {
            Transform |= TextureTransform.Rotated;
            options ^= XyOpts.SwapXY;
            (XOffset, YOffset) = (YOffset, XOffset);
            TextureWidth = texture.Height;
            (TextureHeightMask, TextureWidthMask) = (TextureWidthMask, TextureHeightMask);
        }

        Options = options;

        // before any vectors are live: the native call is slow with the upper halves of the registers in use
        if (rotation is { } angle)
        {
            (float sin, float cos) = MathF.SinCos(angle);
            // wall aligned slopes measure texels along the slope, perpendicular to the first wall
            float stretch = sloped ? MathF.Sqrt(float.FusedMultiplyAdd(slope!.Value, slope.Value, 1f)) : 1f;

            // mirrored copies align to the real sector's point
            Rotation = (sin, cos, sector.FlatAlignPoint ?? sector.Walls[0].PointA, stretch);
        }
    }

    public static PlaneSurface Floor(GameRules rules, MapSector sector, in SectorState state, float eyeZ, WallRows rows) =>
        new(rules, sector, isFloor: true,
            state.Floor - eyeZ,
            state.FloorTexture,
            state.FloorShade,
            state.Settings.HasFlag(MapSectorSettings.SlopeFloor),
            state.FloorSlope,
            state.Settings.HasFlag(MapSectorSettings.RotateFloor) ? state.FloorRotation!.Value : null,
            rows.BottomPtr);

    public static PlaneSurface Ceiling(GameRules rules, MapSector sector, in SectorState state, float eyeZ, WallRows rows) =>
        new(rules, sector, isFloor: false,
            state.Ceiling - eyeZ,
            state.CeilingTexture,
            state.CeilingShade,
            state.Settings.HasFlag(MapSectorSettings.SlopeCeiling),
            state.CeilingSlope,
            state.Settings.HasFlag(MapSectorSettings.RotateCeiling) ? state.CeilingRotation!.Value : null,
            rows.TopPtr);
}
