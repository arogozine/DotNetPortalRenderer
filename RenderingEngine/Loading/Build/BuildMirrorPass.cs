using SoftwareRendererModels.FixedState;
using RenderingEngine.Loading.Common;

namespace RenderingEngine.Loading.Build;

internal static class BuildMirrorPass
{
    internal static void DetermineMirrors(List<SectorBuilder> sectorList, AssetStore assets)
    {
        string placeHolderMirrorTexture = BuildTextureImporter.ToTile(560);
        string mirrorTexture = BuildTextureImporter.ToTile(503);

        Span<SectorBuilder> sectors = CollectionsMarshal.AsSpan(sectorList);

        foreach (SectorBuilder sector in sectors)
        {
            foreach (LineBuilder line in sector.Walls)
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
                line.IsOneWay = false;  // a mirror is seen through, into its own sector
                line.SectorTo = sector.Id;

                middleTexture.Texture = assets.GetTexture(mirrorTexture);
                middleTexture.RenderingOptions |= TextureRenderingOptions.Translucent;
                middleTexture.Alpha = 0.5f;
            }
        }
    }
}
