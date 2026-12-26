using RenderingEngine.Rendering.Memory;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Rendering;

// AI Assisted
/// <summary>
/// the parts of drawing that differ between Doom and Build
/// </summary>
internal abstract unsafe class GameRules : RenderPass
{
    protected GameRules(FrameResources resources) : base(resources)
    {
    }

    // whether a transparent wall texture repeats vertically
    public virtual bool TransparentWallsTile => false;

    public abstract (float xOffset, float yOffset, XyOpts Opts) DetermineOffsets(
        GameTextureInfo textureInfo);

    // repeatedCountBucket lets floor rendering use Temp4 instead of Temp2 so it
    // can run concurrently with ceiling rendering without racing on the same buffer
    public abstract void RenderSkyboxShared(PlayerFrame player,
        RenderColumnStatus renderColumnStatus,
        uint* screenPtr,
        uint* texturePtr,
        int sectorFromX, int sectorToX,
        int* fromYPtr, int* toYPtr,
        int* ceilingStartPtr, int* floorEndPtr,
        int width,
        int textureWidth,
        int textureHeight,
        MemoryPoolBucket repeatedCountBucket);

    public abstract ushort* CalculateTransparentWall(
        ReadOnlySpan<RenderableSector> sectors,
        RenderWindowWallSnapshot renderableWall);
}
