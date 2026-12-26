using SoftwareRendererModels.Assets;

namespace SoftwareRendererModels.Map;

/// <summary>
/// the values of a sector that can change while playing.
/// AI Assisted
/// </summary>
/// <param name="WallShade">for the walls without a shade of their own</param>
public readonly record struct SectorState(
    float Floor, float Ceiling,
    GameTextureInfo FloorTexture, GameTextureInfo CeilingTexture,
    short FloorShade, short CeilingShade,
    short WallShade,
    float? FloorSlope, float? CeilingSlope,
    float? FloorRotation, float? CeilingRotation,
    MapSectorSettings Settings);
