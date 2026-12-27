using SoftwareRendererModels.Geometry;
using DoomAssetLoader.Decorate;
using DoomAssetLoader.Map;
using DoomAssetLoader.Udmf;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.ComponentModel;
using System.Numerics;
using System.Reflection;
using Loading.Common;

namespace Loading.Doom;

// AI Assisted
[SkipLocalsInit]
internal static class DoomSpriteConverter
{
    internal static List<SpriteBuilder> ExtractSprites(scoped ReadOnlySpan<UdmfThing> things, List<DecorateActor>? decorateActors, AssetStore assets)
    {
        var spriteLookup = GetMultiAngleSprites(assets);
        Dictionary<int, GameSpriteAnimation> decorateSpriteLookup = decorateActors is { Count: > 0 }
            ? GetDecorateSprites(decorateActors, assets)
            : [];

        List<SpriteBuilder> sprites = new(things.Length);

        for (int i = 0; i < things.Length; i++)
        {
            UdmfThing thing = things[i];

            switch ((ThingType)thing.Type)
            {
                case ThingType.DeathmatchStart:
                case ThingType.TeleportLanding:
                case ThingType.SpawnSpot:
                case ThingType.MonsterSpawner:
                    continue;
            }

            if (!spriteLookup.TryGetValue((ThingType)thing.Type, out GameSpriteAnimation? spriteAnimationAngle)
                && !decorateSpriteLookup.TryGetValue(thing.Type, out spriteAnimationAngle))
            {
                _ = spriteLookup.TryGetValue(ThingType.RadiationSuit, out spriteAnimationAngle);
                Debug.Assert(spriteAnimationAngle != null);
            }

            var firstTexture = spriteAnimationAngle.AnimationToAngleToTexture.First().First().Texture;

            sprites.Add(new SpriteBuilder
            {
                Id = i,
                Angle = DetermineAngleInRadians(thing.Angle),
                Facing = DetermineAngleInRadians(thing.Angle),
                Location = new Vector2(thing.X, thing.Y),
                Height = thing.Height ?? 0f,
                Texture = new TextureInfoBuilder
                {
                    Texture = firstTexture,
                    RenderingOptions = TextureRenderingOptions.None,
                    Alpha = 1f,
                    XOffset = 0,
                    XScale = null,
                    YOffset = 0,
                    YScale = null,
                    Palette = 0
                },
                AnimationAngle = spriteAnimationAngle
            });
        }


        return sprites;
    }

    private sealed record DoomTextureInfo(
            string Name, char AnimationFrame, float Angle, bool Flipped);

    private static Dictionary<ThingType, GameSpriteAnimation> GetMultiAngleSprites(AssetStore assets)
    {
        // https://doomwiki.org/wiki/Sprite

        string[] textures = assets.TextureNames.Where(IsValidSpriteTextureName).ToArray();
        (ThingType Val, string Code)[] thingCodes = GetThingCodes();
        var multiAngleTextures = new Dictionary<ThingType, GameSpriteAnimation>(119);

        for (int i = 0; i < thingCodes.Length; i++)
        {
            (ThingType Thing, string Code) = thingCodes[i];

            if (BuildSpriteAnimation(textures, Code, assets) is { } animation)
            {
                multiAngleTextures[Thing] = animation;
            }
        }

        return multiAngleTextures;

        static (ThingType Val, string Code)[] GetThingCodes()
        {
            ThingType[] thingTypes = Enum.GetValues<ThingType>();
            var valToCode = new (ThingType Val, string Code)[thingTypes.Length];

            for (int i = 0; i < thingTypes.Length; i++)
            {
                ThingType thing = thingTypes[i];

                FieldInfo field = typeof(ThingType).GetField(thingTypes[i].ToString())!;
                DescriptionAttribute? descriptionAttribute = field
                    .GetCustomAttribute<DescriptionAttribute>();
                Debug.Assert(descriptionAttribute != null);

                valToCode[i] = (thing, descriptionAttribute.Description);
            }

            return valToCode;
        }
    }

    private static Dictionary<int, GameSpriteAnimation> GetDecorateSprites(List<DecorateActor> actors, AssetStore assets)
    {
        string[] textures = assets.TextureNames.Where(IsValidSpriteTextureName).ToArray();
        var decorateSprites = new Dictionary<int, GameSpriteAnimation>(actors.Count);

        foreach (DecorateActor actor in actors)
        {
            if (actor.DoomEdNum is not { } doomEdNum)
            {
                continue;
            }

            if (GetSpawnSpriteCode(actor) is not { } code)
            {
                continue;
            }

            if (BuildSpriteAnimation(textures, code, assets) is { } animation)
            {
                decorateSprites[doomEdNum] = animation;
            }
        }

        return decorateSprites;

        static string? GetSpawnSpriteCode(DecorateActor actor)
        {
            bool inSpawnLabel = false;

            foreach (DecorateStateEntry entry in actor.States)
            {
                switch (entry)
                {
                    case DecorateStateLabel label:
                        inSpawnLabel = label.Name.Equals("Spawn", StringComparison.OrdinalIgnoreCase);
                        break;
                    case DecorateStateDefinition state when inSpawnLabel:
                        return state.Sprite;
                }
            }

            return null;
        }
    }

    private static GameSpriteAnimation? BuildSpriteAnimation(string[] textures, string code, AssetStore assets)
    {
        List<string> foundTextures = textures.Where(x => x.StartsWith(code)).ToList();

        // "NONE"
        if (foundTextures.Count == 0)
        {
            return null;
        }

        var animationFrames = foundTextures
            .SelectMany(GetAnimFrameAndAngle)
            .GroupBy(static x => x.AnimationFrame)
            .OrderBy(static g => g.Key)
            .ToArray();

        TextureAngle[][] animationFramesA = new TextureAngle[animationFrames.Length][];

        for (int a = 0; a < animationFrames.Length; a++)
        {
            DoomTextureInfo[] frames = animationFrames[a]
                .OrderBy(static x => x.Angle)
                .ToArray();

            animationFramesA[a] = new TextureAngle[frames.Length];

            for (int t = 0; t < frames.Length; t++)
            {
                DoomTextureInfo frame = frames[t];
                animationFramesA[a][t] = new TextureAngle(frame.Angle, assets.GetTexture(frame.Name), frame.Flipped);
            }
        }

        return new GameSpriteAnimation
        {
            AnimationToAngleToTexture = animationFramesA
        };
    }

    private static bool IsValidSpriteTextureName(string texture)
    {
        switch (texture.Length)
        {
            case 4:
                return true;
            case 6:
                return !char.IsDigit(texture[4]) && char.IsDigit(texture[5]);
            case 8:
                return !char.IsDigit(texture[4]) && char.IsDigit(texture[5])
                    && !char.IsDigit(texture[6]) && char.IsDigit(texture[7]);
        }

        return false;
    }

    private static DoomTextureInfo[] GetAnimFrameAndAngle(string texture)
    {
        if (texture.Length == 4)
        {
            return [new(texture, 'A', 0f, false)];
        }

        if (texture.Length == 6)
        {
            return [
                new (texture, texture[4], DetermineAngle(texture[5]), false)
            ];
        }

        if (texture.Length == 8)
        {
            return [
                new (texture, texture[4], DetermineAngle(texture[5]), false),
                new (texture, texture[6], DetermineAngle(texture[7]), true),
            ];
        }

        throw new NotImplementedException();
    }

    private static float DetermineAngle(char angleChar)
    {
        Debug.Assert(char.IsDigit(angleChar));

        if (angleChar == '0')
        {
            return 0f;
        }

        int angle = (angleChar - '1') * 45;
        Debug.Assert(angle >= 0 && angle <= (360 - 45));
        return DetermineAngleInRadians(angle);
    }

    internal static List<SpriteBuilder> ExtractSprites(scoped Span<Thing> things, AssetStore assets)
    {
        var spriteLookup = GetMultiAngleSprites(assets);

        List<SpriteBuilder> sprites = new(things.Length);

        for (int i = 0; i < things.Length; i++)
        {
            ref readonly Thing thing = ref things[i];

            switch (thing.Type)
            {
                case ThingType.DeathmatchStart:
                case ThingType.TeleportLanding:
                case ThingType.SpawnSpot:
                case ThingType.MonsterSpawner:
                    continue;
            }

            var firstTexture = spriteLookup[thing.Type].AnimationToAngleToTexture
                .First()
                .First()
                .Texture;

            sprites.Add(new SpriteBuilder
            {
                Id = i,
                Angle = DetermineAngleInRadians(thing.Angle),
                Facing = DetermineAngleInRadians(thing.Angle),
                Location = new Vector2(thing.X, thing.Y),
                Height = 0f,
                Texture = new TextureInfoBuilder
                {
                    Texture = firstTexture,
                    RenderingOptions = TextureRenderingOptions.None,
                    Alpha = 1f,
                    XOffset = 0,
                    XScale = null,
                    YOffset = 0,
                    YScale = null,
                    Palette = 0
                },
                AnimationAngle = spriteLookup[thing.Type]
            });
        }


        return sprites;
    }

    /// <summary>
    /// Doom does not say which sector a thing is in, but the engine needs to know. Sprites outside every sector get -1.
    /// </summary>
    internal static SpriteState[] BuildSprites(List<SpriteBuilder> sprites, scoped ReadOnlySpan<MapSector> sectors)
    {
        var states = new SpriteState[sprites.Count];

        for (int i = 0; i < states.Length; i++)
        {
            SpriteBuilder sprite = sprites[i];
            sprite.SectorId = SectorLocator.FindInnermost(sectors, sprite.Location) ?? -1;
            states[i] = sprite.Build();
        }

        return states;
    }

    private static float DetermineAngleInRadians(int angle)
    {
        return MathF.PI * (angle / 180f);
    }
}
