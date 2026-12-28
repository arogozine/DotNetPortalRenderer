using Tooling;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Textures;

namespace RenderingEngine.Rendering.Flats;

// AI Assisted
// floors and ceilings
internal sealed unsafe class FlatPass
{
    private readonly int _pixelWidth;
    private readonly void* _buffer;
    private readonly float* _rowDistances;
    private readonly WallFrameBuffer _wallFrames;
    private readonly TextureStore _textures;
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly GameRules _rules;

    public FlatPass(FrameResources resources, GameRules rules)
    {
        _pixelWidth = resources.PixelWidth;
        _buffer = resources.Buffer;
        _rowDistances = resources.RowDistances;
        _wallFrames = resources.WallFrames;
        _textures = resources.Textures;
        _rules = rules;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
    }

    // wall aligned slopes measure texels along the slope, perpendicular to the first wall
    private static float SlopeTextureStretch(bool rotated, bool sloped, float? slope)
    {
        return rotated && sloped ? MathF.Sqrt(float.FusedMultiplyAdd(slope!.Value, slope.Value, 1f)) : 1f;
    }

    [SkipLocalsInit]
    public void RenderCeilingVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        RenderColumnStatus* statusPtr = _window.StatusPtr;
        int* ceilingStart = _window.CeilingStartPtr;
        int* wallStartSloped = _rows.TopPtr;
        int* floorEnd = _window.FloorEndPtr;
        int* wallStartClampedPtr = scratch.RowsPtr;
        wallStartClampedPtr += sectorFromX;

        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        bool rotated = state.Settings.HasFlag(MapSectorSettings.RotateCeiling);

        int width = _pixelWidth;

        float pz = frame.Eye.Z;
        float yCeil = state.Ceiling - pz;

        GameTextureInfo ceilingTexture = state.CeilingTexture;

        int textureWidth = ceilingTexture.Width;
        int textureHeightMask = ceilingTexture.Height - 1;
        int textureWidthMask = ceilingTexture.Width - 1;

        (float xOffset, float yOffset, XyOpts xyOpts) = _rules.DetermineOffsets(ceilingTexture);

        // mirrored copies align to the real sector's point
        (float Sin, float Cos, Vector2 Align)? rotation = null;

        // before any vectors are live: the native call is slow with the upper halves of the registers in use
        if (rotated)
        {
            (float sin, float cos) = MathF.SinCos(state.CeilingRotation!.Value);
            rotation = (sin, cos, sector.FlatAlignPoint ?? sector.Walls[0].PointA);
        }

        var transform = TextureTransform.Normal;

        if (xyOpts.HasFlag(XyOpts.FlipX))
        {
            transform |= TextureTransform.FlippedX;
            xyOpts ^= XyOpts.FlipX;
        }

        if (xyOpts.HasFlag(XyOpts.FlipY))
        {
            transform |= TextureTransform.FlippedY;
            xyOpts ^= XyOpts.FlipY;
        }

        if (xyOpts.HasFlag(XyOpts.SwapXY))
        {
            transform |= TextureTransform.Rotated;
            xyOpts ^= XyOpts.SwapXY;
            (xOffset, yOffset) = (yOffset, xOffset);
            textureWidth = ceilingTexture.Height;
            (textureHeightMask, textureWidthMask) = (textureWidthMask, textureHeightMask);
        }

        ref readonly uint ceilingTextureRef = ref _textures.GetBinaryRef<uint>(ceilingTexture.Texture, state.CeilingTexture.Palette, state.CeilingShade, transform);
        uint* screenPtr = (uint*)_buffer;

        Span<ushort> repeatedCount = new(scratch.RunsPtr + sectorFromX, sectorToX - sectorFromX + 1);
        repeatedCount.Fill((ushort)repeatedCount.Length);

        for (int x = sectorFromX; x <= sectorToX; x++)
        {
            RenderColumnStatus columnStatus = statusPtr[x];

            if (!columnStatus.CeilingRenderable)
            {
                repeatedCount[x - sectorFromX] = 0;
                continue;
            }

            int floorEndY = floorEnd[x];
            int ceilingStartY = ceilingStart[x];

            wallStartClampedPtr[x - sectorFromX] = SharedHelpers.Clamp(wallStartSloped[x], ceilingStartY, floorEndY);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        fixed (ushort* repeatedCountPtr = repeatedCount)
        fixed (uint* texturePtr = &ceilingTextureRef)
        {
            RenderFloorOrCeilingColumn(in frame.EyeV, repeatedCountPtr, screenPtr, texturePtr, sectorFromX, sectorToX, wallStartClampedPtr, ceilingStart + sectorFromX, width,
                yCeil, yOffset, xOffset, textureWidth,
                textureHeightMask, textureWidthMask, rotation, xyOpts, sector, in state, frame.Sectors.MirrorOf(sector), state.Settings.HasFlag(MapSectorSettings.SlopeCeiling) ? false : null,
                SlopeTextureStretch(rotated, state.Settings.HasFlag(MapSectorSettings.SlopeCeiling), state.CeilingSlope));
        }
    }

    [SkipLocalsInit]
    public void RenderFloorVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        RenderColumnStatus* statusPtr = _window.StatusPtr;
        int* wallEnd = _rows.BottomPtr;
        int* floorEnd = _window.FloorEndPtr;
        int* ceilingStart = _window.CeilingStartPtr;
        int* wallEndClampedPtr = scratch.RowsPtr;
        wallEndClampedPtr += sectorFromX;

        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        bool rotated = state.Settings.HasFlag(MapSectorSettings.RotateFloor);
        GameTextureInfo floorTexture = state.FloorTexture;
        int width = _pixelWidth;

        float yfloor = state.Floor - frame.Eye.Z;

        int textureWidth = floorTexture.Width;

        int textureHeightMask = floorTexture.Height - 1;
        int textureWidthMask = floorTexture.Width - 1;

        (float xOffset, float yOffset, XyOpts xyOpts) = _rules.DetermineOffsets(floorTexture);

        var transform = TextureTransform.Normal;

        if (xyOpts.HasFlag(XyOpts.FlipX))
        {
            transform |= TextureTransform.FlippedX;
            xyOpts ^= XyOpts.FlipX;
        }

        if (xyOpts.HasFlag(XyOpts.FlipY))
        {
            transform |= TextureTransform.FlippedY;
            xyOpts ^= XyOpts.FlipY;
        }

        if (xyOpts.HasFlag(XyOpts.SwapXY))
        {
            transform |= TextureTransform.Rotated;
            xyOpts ^= XyOpts.SwapXY;
            (xOffset, yOffset) = (yOffset, xOffset);
            textureWidth = floorTexture.Height;
            (textureHeightMask, textureWidthMask) = (textureWidthMask, textureHeightMask);
        }

        ref readonly uint floorTextureRef = ref _textures.GetBinaryRef<uint>(floorTexture.Texture, state.FloorTexture.Palette, state.FloorShade, transform);
        uint* screenPtr = (uint*)_buffer;

        // panning is in the wall frame, independent of where the wall sits
        (float Sin, float Cos, Vector2 Align)? rotation = null;

        // before any vectors are live: the native call is slow with the upper halves of the registers in use
        if (rotated)
        {
            (float sin, float cos) = MathF.SinCos(state.FloorRotation!.Value);
            rotation = (sin, cos, sector.FlatAlignPoint ?? sector.Walls[0].PointA);
        }

        Span<ushort> repeatedCount = new(scratch.RunsPtr + sectorFromX, sectorToX - sectorFromX + 1);
        repeatedCount.Fill((ushort)repeatedCount.Length);

        for (int x = sectorFromX; x <= sectorToX; x++)
        {
            RenderColumnStatus columnStatus = statusPtr[x];

            if (!columnStatus.FloorRenderable)
            {
                repeatedCount[x - sectorFromX] = 0;
                continue;
            }

            int floorEndY = floorEnd[x];
            int ceilingStartY = ceilingStart[x];

            wallEndClampedPtr[x - sectorFromX] = SharedHelpers.Clamp(wallEnd[x], ceilingStartY, floorEndY);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        fixed (ushort* repeatedCountPtr = repeatedCount)
        fixed (uint* texturePtr = &floorTextureRef)
        {
            RenderFloorOrCeilingColumn(in frame.EyeV, repeatedCountPtr, screenPtr, texturePtr, sectorFromX, sectorToX, floorEnd + sectorFromX, wallEndClampedPtr, width,
                yfloor, yOffset, xOffset, textureWidth,
                textureHeightMask, textureWidthMask, rotation, xyOpts, sector, in state, frame.Sectors.MirrorOf(sector), state.Settings.HasFlag(MapSectorSettings.SlopeFloor) ? true : null,
                SlopeTextureStretch(rotated, state.Settings.HasFlag(MapSectorSettings.SlopeFloor), state.FloorSlope));
        }
    }

    // inlined into the callers, frames take a few percent longer
    [MethodImpl(MethodImplOptions.NoInlining)]
    [SkipLocalsInit]
    private void RenderFloorOrCeilingColumn(
        in EyeVectors eyeV,
        ushort* repeatedCount,
        uint* screenPtr,
        uint* texturePtr,
        int sectorFrom, int sectorTo,
        int* floorTo,
        int* floorFrom,
        int width,
        float cameraPosition,
        float yOffset,
        float xOffset,
        int textureWidth,
        int textureHeightMask,
        int textureWidthMask,
        (float Sin, float Cos, Vector2 Align)? rotation,
        XyOpts xyOpts,
        MapSector sector,
        in SectorState state,
        MirrorInfo? mirror,
        bool? slopeFloor,
        float rotatedStretch
    )
    {
        // textures are sampled in real map coordinates, so a mirrored view maps its coordinates back
        (Vector3 Point, Vector3 Normal, float Height)? slope = null;

        if (slopeFloor is { } floorSlope)
        {
            (Vector3 point, Vector3 normal) = floorSlope ? ViewSlopeMath.CalculatePlaneNormalFloor(sector, in state, _wallFrames)
                : ViewSlopeMath.CalculatePlaneNormalCeil(sector, in state, _wallFrames);

            slope = (point, normal, floorSlope ? state.Floor : state.Ceiling);
        }

        var mapping = new FlatMapping(in eyeV, cameraPosition, xOffset, yOffset, textureWidth, textureHeightMask, textureWidthMask, xyOpts, mirror,
            rotation is { } turn ? (turn.Sin, turn.Cos, turn.Align, rotatedStretch) : null, slope);

        var spans = new PlaneSpans(repeatedCount, floorFrom, floorTo, sectorFrom, sectorTo);
        mapping.Draw<DrawSimplePixel>(in spans, _rowDistances, texturePtr, screenPtr, width);
    }
}
