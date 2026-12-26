namespace SoftwareRendererModels.FixedState;

// AI Assisted
internal static class ModelExtensions
{
    extension (MapSectorSettings sectorSettings)
    {
        public bool Sloped => (sectorSettings & (MapSectorSettings.SlopeCeiling | MapSectorSettings.SlopeFloor)) != MapSectorSettings.None;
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

        /// <summary>
        /// how far a Build sprite's image is moved from its position, in map units: the sprite's offsets plus its tile's.
        /// Positive X is to the left of an unflipped image and positive Y is up. Zero for Doom.
        /// </summary>
        public (float X, float Y) GetSpriteOffsets()
        {
            if (gameTextureInfo.Texture is not BuildTexture tile)
            {
                return default;
            }

            (float xScale, float yScale) = gameTextureInfo.GetScale();

            return ((gameTextureInfo.XOffset + tile.LeftOffset) * xScale, (gameTextureInfo.YOffset + tile.TopOffset) * yScale);
        }

        public (float XScale, float YScale) GetScale()
        {
            return (gameTextureInfo.XScale ?? 1f, gameTextureInfo.YScale ?? 1f);
        }
    }
}
