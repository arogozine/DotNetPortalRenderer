using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
// builds sectors one at a time, with wall indices that never repeat, so any of them can share a WallFrameBuffer
internal static class TestSectors
{
    private static int _nextWallIndex;

    public static int NextWallIndex() => Interlocked.Increment(ref _nextWallIndex) - 1;

    public static RenderableSector Parse(SectorDefinition definition) => RenderableSector.Create(definition, NextWallIndex);
}
