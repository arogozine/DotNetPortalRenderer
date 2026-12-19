using BuildAssetLoader.Map;
using RenderingEngine.Engine;
using SoftwareRendererModels;
using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace RenderingEngine.MapLoader;

internal static class BuildSpriteConverter
{
    internal static SpriteDefinition[] ExtractSprites(Span<SpriteType> spritesTypes, Span<SectorType> grpSectors,
        Dictionary<int, ConAnimationImporter.SpriteAnimationInfo> spriteToAngleFrames, AssetStore assets)
    {
        var lookup = ParseGameSpriteAnimation();
        SpriteDefinition[] sprites = new SpriteDefinition[spritesTypes.Length];

        for (int i = 0; i < spritesTypes.Length; i++)
        {
            ref SpriteType sprite = ref spritesTypes[i];

            ref SectorType sector = ref grpSectors[sprite.SectorNumber];

            float angle = BuildMapConverter.DetermineAngleInRadians(sprite.Angle);

            string textureName = BuildTextureImporter.ToTile(sprite.PicNum);

            GameTexture texture = assets.GetTexture(textureName);

            // On sprite Z location
            // "This is the actor's current z coordinate in the map. Note that unless the sprite's cstat has bit 8 (128) set, this position refers to the base of the sprite, not the center."
            // https://wiki.eduke32.com/wiki/Z
            int yRepeat = sprite.CStat.HasFlag(SpriteCStat.RealCentered) ? sprite.YRepeat >> 1 : sprite.YRepeat;
            int xRepeat = sprite.XRepeat;

            float elevation = BuildMapConverter.DetermineZLocation(sprite.Z - sector.FloorZ);
            float textureHeight = (texture.Height * yRepeat) >> 5;

            float xScale = ((texture.Width * xRepeat) >> 5) / (float)texture.Width;
            float yScale = textureHeight / texture.Height;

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
                sprites[i] = new WallSprite
                {
                    Id = i,
                    Angle = angle,
                    Location = new Vector2(BuildMapConverter.DetermineXLocation(sprite.X), BuildMapConverter.DetermineYLocation(sprite.Y)),
                    Height = elevation,
                    TwoSided = !sprite.CStat.HasFlag(SpriteCStat.OneSided),
                    Texture = new GameTextureInfo
                    {
                        Texture = assets.GetTexture(textureName),
                        RenderingOptions = ToRenderingOptions(sprite.CStat),
                        XScale = xScale,
                        YScale = yScale,
                        Alpha = 1f,
                        XOffset = 0,
                        YOffset = 0,
                        Palette = sprite.Pal,
                    },
                    SectorId = sprite.SectorNumber,
                    Shade = sprite.Shade
                };
            }
            else if (sprite.CStat.HasFlag(SpriteCStat.Floor))
            {
                sprites[i] = new FloorSprite
                {
                    Id = i,
                    Angle = angle,
                    OneSided = sprite.CStat.HasFlag(SpriteCStat.OneSided),
                    VisibleFromBelow = sprite.CStat.HasFlag(SpriteCStat.YFlipped),
                    Location = new Vector2(BuildMapConverter.DetermineXLocation(sprite.X), BuildMapConverter.DetermineYLocation(sprite.Y)),
                    Height = elevation,
                    Texture = new GameTextureInfo
                    {
                        Texture = assets.GetTexture(textureName),
                        RenderingOptions = ToRenderingOptions(sprite.CStat),
                        XScale = xScale,
                        YScale = yScale,
                        Alpha = 1f,
                        XOffset = 0,
                        YOffset = 0,
                        Palette = sprite.Pal,
                    },
                    SectorId = sprite.SectorNumber,
                    Shade = sprite.Shade
                };
            }
            else
            {
                _ = lookup.TryGetValue(sprite.PicNum, out GameSpriteAnimation? animationAngle);

                sprites[i] = new SpriteDefinition
                {
                    Id = i,
                    Angle = angle,
                    Location = new Vector2(BuildMapConverter.DetermineXLocation(sprite.X), BuildMapConverter.DetermineYLocation(sprite.Y)),
                    Height = elevation,
                    Texture = new GameTextureInfo
                    {
                        Texture = assets.GetTexture(textureName),
                        RenderingOptions = ToRenderingOptions(sprite.CStat),
                        XScale = xScale,
                        YScale = yScale,
                        Alpha = 1f,
                        XOffset = 0,
                        YOffset = 0,
                        Palette = sprite.Pal
                    },
                    SectorId = sprite.SectorNumber,
                    Shade = sprite.Shade,
                    AnimationAngle = animationAngle,
                    Facing = MathF.PI - angle // AI Assisted: Build's x axis is mirrored in the world
                };
            }
        }

        Precalculations.PrecalculateWallSprites(sprites);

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
