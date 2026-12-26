using SoftwareRendererModels;
using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.Map;
using RenderingEngine;
using System.Numerics;

namespace RegressionTools;

// AI Assisted
/// <summary>the fixed places a map is seen from by the frame hashes and the performance runs</summary>
internal static class Viewpoints
{
    private const int SpriteViewpoints = 48;
    private const float ViewDistance = 96f;

    public static IEnumerable<(float X, float Y, float Z, int Sector, string Label)> Of(GameSession session)
    {
        (float sx, float sy, float sz) = session.Player.Where;
        yield return (sx, sy, sz, session.Player.Sector, "spawn");

        // sprites spread over the whole map, each seen from the four sides
        MapSector[] sectors = session.Map.Sectors;
        SpriteState[] sprites = session.Map.InitialSprites.Where(static s => s.SectorId >= 0).ToArray();
        int stride = Math.Max(1, sprites.Length / SpriteViewpoints);
        Vector2[] sides = [new(0f, -ViewDistance), new(ViewDistance, 0f), new(0f, ViewDistance), new(-ViewDistance, 0f)];

        for (int i = 0; i < sprites.Length; i += stride)
        {
            SpriteState sprite = sprites[i];
            Vector2 eye = sprite.Location + sides[i / stride % sides.Length];

            if (SectorLocator.FindConnected(sectors, sprite.SectorId, eye) is not { } sector)
            {
                continue;
            }

            float z = session.Map.InitialSectors[sectors[sector].StateId].Floor + MapConstants.PlayerHeight;

            yield return (eye.X, eye.Y, z, sector, $"sprite{i}");
        }
    }
}
