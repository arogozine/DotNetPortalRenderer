using BuildAssetLoader.Map;
using SoftwareRendererModels.Assets;
using System.Numerics;
using Loading.Common;

namespace Loading.Build;

// AI Assisted
internal static class BuildSpriteConverter
{
    internal static SpriteBuilder[] ExtractSprites(
        scoped Span<SpriteType> spritesTypes,
        scoped Span<SectorType> grpSectors,
        Dictionary<int, ConAnimationImporter.SpriteAnimationInfo> spriteToAngleFrames, AssetStore assets)
    {
        var lookup = ParseGameSpriteAnimation();
        SpriteBuilder[] sprites = new SpriteBuilder[spritesTypes.Length];

        for (int i = 0; i < spritesTypes.Length; i++)
        {
            ref readonly SpriteType sprite = ref spritesTypes[i];

            ref readonly SectorType sector = ref grpSectors[sprite.SectorNumber];

            float angle = BuildMapConverter.DetermineAngleInRadians(sprite.Angle);

            string textureName = BuildTextureImporter.ToTile(sprite.PicNum);

            GameTexture texture = assets.GetTexture(textureName);

            // "This is the actor's current z coordinate in the map. Note that unless the sprite's cstat has bit 8 (128) set, this position refers to the base of the sprite, not the center."
            // https://wiki.eduke32.com/wiki/Z
            // a floor sprite has no vertical anchor, so RealCentered does not change it. Wall wins when both are set.
            bool isFloor = (sprite.CStat & (SpriteCStat.Wall | SpriteCStat.Floor)) == SpriteCStat.Floor;
            int yRepeat = sprite.YRepeat;
            int xRepeat = sprite.XRepeat;

            float elevation = BuildMapConverter.DetermineZLocation(sprite.Z - sector.FloorZ);

            if (sprite.CStat.HasFlag(SpriteCStat.RealCentered) && !isFloor)
            {
                // Z is the middle, and Build rounds the middle of an odd height up
                elevation -= (texture.Height + (texture.Height & 1)) * yRepeat / 64f;
            }

            float textureHeight = (texture.Height * yRepeat) >> 5;

            float xScale = ((texture.Width * xRepeat) >> 5) / (float)texture.Width;
            float yScale = textureHeight / texture.Height;

            float alpha = sprite.CStat.HasFlag(SpriteCStat.Translucent) ? 0.5f : 1f;

            Dictionary<string, int>? additionalInfo = null;

            if (sprite.HiTag != default)
            {
                additionalInfo ??= [];
                additionalInfo.Add(nameof(SpriteType.HiTag), sprite.HiTag);
            }

            if (sprite.LoTag != default)
            {
                additionalInfo ??= [];
                additionalInfo.Add(nameof(SpriteType.LoTag), sprite.LoTag);
            }

            if (sprite.CStat.HasFlag(SpriteCStat.Wall))
            {
                sprites[i] = new WallSpriteBuilder
                {
                    Id = i,
                    Angle = angle,
                    Location = new Vector2(BuildMapConverter.DetermineXLocation(sprite.X), BuildMapConverter.DetermineYLocation(sprite.Y)),
                    Height = elevation,
                    TwoSided = !sprite.CStat.HasFlag(SpriteCStat.OneSided),
                    Texture = new TextureInfoBuilder
                    {
                        Texture = assets.GetTexture(textureName),
                        RenderingOptions = ToRenderingOptions(sprite.CStat),
                        XScale = xScale,
                        YScale = yScale,
                        Alpha = alpha,
                        XOffset = sprite.XOffset,
                        YOffset = sprite.YOffset,
                        Palette = sprite.Pal,
                    },
                    SectorId = sprite.SectorNumber,
                    Shade = sprite.Shade
                };
            }
            else if (sprite.CStat.HasFlag(SpriteCStat.Floor))
            {
                sprites[i] = new FloorSpriteBuilder
                {
                    Id = i,
                    Angle = angle,
                    OneSided = sprite.CStat.HasFlag(SpriteCStat.OneSided),
                    VisibleFromBelow = sprite.CStat.HasFlag(SpriteCStat.YFlipped),
                    Location = new Vector2(BuildMapConverter.DetermineXLocation(sprite.X), BuildMapConverter.DetermineYLocation(sprite.Y)),
                    Height = elevation,
                    Texture = new TextureInfoBuilder
                    {
                        Texture = assets.GetTexture(textureName),
                        RenderingOptions = ToRenderingOptions(sprite.CStat),
                        XScale = xScale,
                        YScale = yScale,
                        Alpha = alpha,
                        XOffset = sprite.XOffset,
                        YOffset = sprite.YOffset,
                        Palette = sprite.Pal,
                    },
                    SectorId = sprite.SectorNumber,
                    Shade = sprite.Shade
                };
            }
            else
            {
                _ = lookup.TryGetValue(sprite.PicNum, out GameSpriteAnimation? animationAngle);

                sprites[i] = new SpriteBuilder
                {
                    Id = i,
                    Angle = angle,
                    Location = new Vector2(BuildMapConverter.DetermineXLocation(sprite.X), BuildMapConverter.DetermineYLocation(sprite.Y)),
                    Height = elevation,
                    Texture = new TextureInfoBuilder
                    {
                        Texture = assets.GetTexture(textureName),
                        RenderingOptions = ToRenderingOptions(sprite.CStat),
                        XScale = xScale,
                        YScale = yScale,
                        Alpha = alpha,
                        XOffset = sprite.XOffset,
                        YOffset = sprite.YOffset,
                        Palette = sprite.Pal
                    },
                    SectorId = sprite.SectorNumber,
                    Shade = sprite.Shade,
                    AnimationAngle = animationAngle,
                    Facing = MathF.PI - angle  // Build's x axis is mirrored in the world
                };
            }
        }


        return sprites;

        static TextureRenderingOptions ToRenderingOptions(SpriteCStat stat)
        {
            TextureRenderingOptions options = default;

            if (stat.HasFlag(SpriteCStat.XFlipped))
            {
                options |= TextureRenderingOptions.FlipX;
            }

            if (stat.HasFlag(SpriteCStat.YFlipped))
            {
                options |= TextureRenderingOptions.FlipY;
            }

            if (stat.HasFlag(SpriteCStat.Translucent))
            {
                options |= TextureRenderingOptions.Translucent;
            }

            return options;
        }

        Dictionary<int, GameSpriteAnimation> ParseGameSpriteAnimation()
        {
            Dictionary<int, GameSpriteAnimation> lookup = [];

            foreach ((int key, ConAnimationImporter.SpriteAnimationInfo info) in spriteToAngleFrames)
            {
                TextureAngle[][] frames = new TextureAngle[info.Frames.Length][];

                for (int frame = 0; frame < frames.Length; frame++)
                {
                    frames[frame] = info.Frames[frame]
                        .Select(x => new TextureAngle(x.Angle ?? 0f, assets.GetTexture(BuildTextureImporter.ToTile((short)x.Sprite)), x.Flipped))
                        .ToArray();
                }

                lookup[key] = new GameSpriteAnimation
                {
                    AnimationToAngleToTexture = frames,
                    FrameSeconds = info.FrameSeconds
                };
            }

            return lookup;
        }
    }
}
