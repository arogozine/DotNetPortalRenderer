using Tooling;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Snapshot;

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

    public void RenderCeilingVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        PlaneSurface surface = PlaneSurface.Ceiling(_rules, sector, in state, frame.Eye.Z, _rows);

        RenderPlane(in frame, sector, in state, in surface, sectorFromX, sectorToX, scratch);
    }

    public void RenderFloorVector(
        in FrameContext frame,
        MapSector sector,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        PlaneSurface surface = PlaneSurface.Floor(_rules, sector, in state, frame.Eye.Z, _rows);

        RenderPlane(in frame, sector, in state, in surface, sectorFromX, sectorToX, scratch);
    }

    [SkipLocalsInit]
    private void RenderPlane(
        in FrameContext frame,
        MapSector sector,
        in SectorState state,
        in PlaneSurface surface,
        int sectorFromX, int sectorToX,
        ColumnScratch scratch)
    {
        RenderColumnStatus* statusPtr = _window.StatusPtr;
        int* ceilingStart = _window.CeilingStartPtr;
        int* floorEnd = _window.FloorEndPtr;
        int* wallRows = surface.WallRowsPtr;
        RenderColumnStatus renderable = surface.Renderable;
        int* clampedPtr = scratch.RowsPtr + sectorFromX;

        ref readonly uint textureRef = ref _textures.GetBinaryRef<uint>(surface.Texture.Texture, surface.Texture.Palette, surface.Shade, surface.Transform);

        Span<ushort> repeatedCount = new(scratch.RunsPtr + sectorFromX, sectorToX - sectorFromX + 1);
        repeatedCount.Fill((ushort)repeatedCount.Length);

        for (int x = sectorFromX; x <= sectorToX; x++)
        {
            if (!statusPtr[x].HasFlag(renderable))
            {
                repeatedCount[x - sectorFromX] = 0;
                continue;
            }

            clampedPtr[x - sectorFromX] = SharedHelpers.Clamp(wallRows[x], ceilingStart[x], floorEnd[x]);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCount);

        fixed (ushort* repeatedCountPtr = repeatedCount)
        fixed (uint* texturePtr = &textureRef)
        {
            // a floor runs from the wall down, a ceiling down to the wall
            var spans = surface.IsFloor
                ? new PlaneSpans(repeatedCountPtr, clampedPtr, floorEnd + sectorFromX, sectorFromX, sectorToX)
                : new PlaneSpans(repeatedCountPtr, ceilingStart + sectorFromX, clampedPtr, sectorFromX, sectorToX);

            DrawPlane(in frame.Eye, sector, in state, in surface, frame.Sectors.MirrorOf(sector), in spans, texturePtr);
        }
    }

    // inlined into the caller, frames take a few percent longer
    [MethodImpl(MethodImplOptions.NoInlining)]
    [SkipLocalsInit]
    private void DrawPlane(
        in Eye eye,
        MapSector sector,
        in SectorState state,
        in PlaneSurface surface,
        MirrorInfo? mirror,
        in PlaneSpans spans,
        uint* texturePtr)
    {
        // textures are sampled in real map coordinates, so a mirrored view maps its coordinates back
        (Vector3 Point, Vector3 Normal, float Height)? slope = null;

        if (surface.Sloped)
        {
            (Vector3 point, Vector3 normal) = surface.IsFloor ? ViewSlopeMath.CalculatePlaneNormalFloor(sector, in state, _wallFrames)
                : ViewSlopeMath.CalculatePlaneNormalCeil(sector, in state, _wallFrames);

            slope = (point, normal, surface.IsFloor ? state.Floor : state.Ceiling);
        }

        var mapping = new FlatMapping(in eye, surface.Height, surface.XOffset, surface.YOffset,
            surface.TextureWidth, surface.TextureHeightMask, surface.TextureWidthMask, surface.Options, mirror, surface.Rotation, slope);

        mapping.Draw<DrawSimplePixel>(in spans, _rowDistances, texturePtr, (uint*)_buffer, _pixelWidth);
    }
}
