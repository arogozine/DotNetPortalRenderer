namespace SoftwareRendererModels.RenderState;

[Flags]
public enum WallCacheState : byte
{
    None = 0,
    Rotated = 1,
    PlaneCalculated = 2,
}
