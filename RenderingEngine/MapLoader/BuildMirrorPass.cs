using RenderingEngine.Engine;
using SoftwareRendererModels;

namespace RenderingEngine.MapLoader;

internal static class BuildMirrorPass
{
    internal static void DetermineMirrors(List<MapSector> sectorList, AssetStore assets)
    {
        string placeHolderMirrorTexture = BuildTextureImporter.ToTile(560);
        string mirrorTexture = BuildTextureImporter.ToTile(503);

        Span<MapSector> sectors = CollectionsMarshal.AsSpan(sectorList);

        foreach (MapSector sector in sectors)
        {
            foreach (Line line in sector.Walls)
            {
                var middleTexture = line.MiddleTexture;

                if (middleTexture is null || line.SectorTo is null)
                {
                    continue;
                }

                if (middleTexture.Name != placeHolderMirrorTexture)
                {
                    continue;
                }

                line.IsMirror = true;
                line.SectorTo = sector.Id;

                middleTexture.Texture = assets.GetTexture(mirrorTexture);
                middleTexture.RenderingOptions |= TextureRenderingOptions.Translucent;
                middleTexture.Alpha = 0.5f;
            }
        }
    }
}
