using RenderingEngine.Engine;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;

namespace RenderingEngine;

internal static class ModelExtensions
{
    extension (Vector2 vector)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Deconstruct(out float item1, out float item2)
        {
            item1 = vector.X;
            item2 = vector.Y;
        }
    }

    extension (MapSectorSettings sectorSettings)
    {
        public bool Sloped => (sectorSettings & (MapSectorSettings.SlopeCeiling | MapSectorSettings.SlopeFloor)) != MapSectorSettings.None; // AI Assisted: fixed operator-precedence bug (& binds tighter than |)
    }

    extension(TextureRenderingOptions options)
    {
        public bool IsSkybox => options.HasFlag(TextureRenderingOptions.Skybox);
        public bool IsFlippedX => options.HasFlag(TextureRenderingOptions.FlipX);
        public bool IsFlippedY => options.HasFlag(TextureRenderingOptions.FlipY);
    }

    extension(GameTextureInfo gameTextureInfo)
    {
        public (float Width, float Height) GetScaledDimensions()
        {
            (float xScale, float yScale) = gameTextureInfo.GetScale();

            return (gameTextureInfo.Width * xScale, gameTextureInfo.Height * yScale);
        }

        public (float XScale, float YScale) GetScale()
        {
            return (gameTextureInfo.XScale ?? 1f, gameTextureInfo.YScale ?? 1f);
        }
    }

    extension(RenderColumnStatus status)
    {
        public bool IsFinished => status.HasFlag(RenderColumnStatus.FinishedRendering);
        public bool IsCalculated => status.HasFlag(RenderColumnStatus.Calculated);
        public bool CeilingRenderable => status.HasFlag(RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderCeiling);
        public bool FloorRenderable => status.HasFlag(RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderFloor);
        public bool WallRenderable => status.HasFlag(RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall);
        public bool PortalRenderable => status.HasFlag(RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderPortal);
    }
}
