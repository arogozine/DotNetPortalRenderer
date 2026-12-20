using BuildAssetLoader.Con;
using SoftwareRendererModels.FixedState;
using RenderingEngine.Loading.Common;

namespace RenderingEngine.Loading.Build;

internal static class ConAnimationImporter
{
    public static Dictionary<int, SpriteAnimationInfo> ExtractSpriteAngleInfo(string defsConPath, string gameConPath, AssetStore assets)
    {
        List<ConToken> defsTokens = ConParser.Parse(File.ReadAllText(defsConPath));
        List<ConToken> gameConTokens = ConParser.Parse(File.ReadAllText(gameConPath));

        List<Command> commands = ConTreeBuilder.Build(defsTokens);
        commands.AddRange(ConTreeBuilder.Build(gameConTokens));

        Dictionary<string, DefineCommand> defines = commands
            .OfType<DefineCommand>()
            .ToDictionary(static x => x.Name, static x => x);

        var actors = commands
            .OfType<BaseActorCommand>()
            .ToDictionary(static x => x.PicNum, static x => x);

        var aiCommandToAction = commands
            .OfType<AiCommand>()
            .ToDictionary(static x => x.Name, static x => x.Action);

        var actions = commands.OfType<ActionCommand>()
            .ToDictionary(static x => x.Name, static x => x);

        Dictionary<int, SpriteAnimationInfo> spriteToActions = [];

        foreach (var actor in actors.Values)
        {
            string? action = actor.Action;
            string picNum = actor.PicNum;
            string cActorPicNum = picNum;

            if (action == null)
            {
                if (actor.Body.Count == 0)
                {
                    continue;
                }

                if (TryGet(actor, out ActionCommand? actionCommandBody))
                {
                    action = actionCommandBody.Name;
                }
                else if (TryGet(actor, out AiInvokeCommand? aiInvoke) && aiCommandToAction.TryGetValue(aiInvoke.Name, out string? actionName))
                {
                    action = actionName;
                }
                else
                {
                    // AI Assisted: actors such as OCTABRAIN only start their ai inside a nested "ifai 0" block
                    action = FindNestedAction(actor.Body, aiCommandToAction, actions);

                    if (action == null)
                    {
                        continue;
                    }
                }
            }

            Debug.Assert(action != null);

            if (!actions.TryGetValue(action, out ActionCommand? actionCommand))
            {
                continue;
            }

            if (TryGet(actor, out CActorCommand? cActor) && actors.TryGetValue(cActor.Name, out BaseActorCommand? command))
            {
                cActorPicNum = command.PicNum;
            }

            if (!defines.TryGetValue(picNum, out DefineCommand? defineCommand))
            {
                continue;
            }

            if (!defines.TryGetValue(cActorPicNum, out DefineCommand? cActorDefineCommand))
            {
                continue;
            }

            int defineNumber = int.Parse(defineCommand.Value);
            int cActorDefineNumber = int.Parse(cActorDefineCommand.Value);

            Debug.Assert(assets.HasTexture(BuildTextureImporter.ToTile(defineNumber)));
            Debug.Assert(assets.HasTexture(BuildTextureImporter.ToTile(cActorDefineNumber)));

            if (DetermineSpriteAngles(cActorDefineNumber, actionCommand, tile => assets.HasTexture(BuildTextureImporter.ToTile(tile)), out SpriteAnimationInfo? spriteAngleInfo))
            {
                spriteToActions.Add(defineNumber, spriteAngleInfo);
            }
        }

        return spriteToActions;

        // AI Assisted: first known action, in source order, started anywhere inside the nested code blocks
        static string? FindNestedAction(List<Command> body, Dictionary<string, string> aiToAction,
            Dictionary<string, ActionCommand> knownActions)
        {
            foreach (Command command in body)
            {
                string? found = command switch
                {
                    ActionCommand a when knownActions.ContainsKey(a.Name) => a.Name,
                    AiInvokeCommand ai when aiToAction.TryGetValue(ai.Name, out string? name) && knownActions.ContainsKey(name) => name,
                    ConditionalStructure c => FindNestedAction(c.Body, aiToAction, knownActions)
                        ?? (c.ElseBody is null ? null : FindNestedAction(c.ElseBody, aiToAction, knownActions)),
                    LoopStructure l => FindNestedAction(l.Body, aiToAction, knownActions),
                    SwitchCommand s => s.Cases.Select(x => FindNestedAction(x.Body, aiToAction, knownActions)).FirstOrDefault(static x => x != null),
                    _ => null
                };

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        static bool TryGet<C>(Structure action, [NotNullWhen(true)] out C? command)
            where C : Command
        {
            if (action.Body.Count > 0)
            {
                command = (C?)action.Body.FirstOrDefault(static (x) => x is C);
                return command != null;
            }

            command = null;
            return false;
        }
    }

    internal record class SpriteAngleRotation(int Sprite, bool Flipped, float? Angle);

    // AI Assisted: a CON action's animation. Every frame lists the views that have art; frames advance every FrameSeconds.
    internal sealed record SpriteAnimationInfo(SpriteAngleRotation[][] Frames, float FrameSeconds);

    private const float GameTicsPerSecond = 30f;

    private const int ConTicsPerGameTic = 4;

    // AI Assisted
    internal static bool DetermineSpriteAngles(int startSprite, ActionCommand actionCommand, Func<int, bool> hasTile,
        [NotNullWhen(true)] out SpriteAnimationInfo? animation)
    {
        animation = null;

        if (actionCommand.ViewType is not { } viewType)
        {
            return false;
        }

        ReadOnlySpan<byte> viewTiles = SpriteViewTable.GetTiles(viewType);

        if (viewTiles.IsEmpty)
        {
            return false;
        }

        int increment = actionCommand.IncValue ?? 1;
        int frameCount = increment == 0 ? 1 : Math.Max(actionCommand.Frames ?? 1, 1);
        int firstTile = startSprite + (actionCommand.StartFrame ?? 0);
        float angleStep = MathF.Tau / viewTiles.Length;

        // a frame is viewType tiles wide, and the CON advances by increment frames at a time
        int tileStride = increment * viewType;

        SpriteAngleRotation[]?[] built = new SpriteAngleRotation[frameCount][];
        List<SpriteAngleRotation> views = new(viewTiles.Length);

        for (int frame = 0; frame < frameCount; frame++)
        {
            views.Clear();
            int frameStart = firstTile + frame * tileStride;

            for (int i = 0; i < viewTiles.Length; i++)
            {
                int tile = frameStart + viewTiles[i] - 1;

                // Tiles can be empty in the ART files, and the original engine draws nothing for them.
                // Skipping the view lets the nearest drawn view stand in rather than the sprite vanishing.
                if (hasTile(tile))
                {
                    views.Add(new SpriteAngleRotation(tile, SpriteViewTable.IsMirrored(viewType, i), i * angleStep));
                }
            }

            built[frame] = views.Count == 0 ? null : views.ToArray();
        }

        int firstDrawn = Array.FindIndex(built, static x => x is not null);

        if (firstDrawn < 0)
        {
            return false;
        }

        // a frame without any art repeats its neighbour so the animation keeps its timing
        SpriteAngleRotation[] previous = built[firstDrawn]!;
        SpriteAngleRotation[][] frames = new SpriteAngleRotation[frameCount][];

        for (int frame = 0; frame < frameCount; frame++)
        {
            previous = built[frame] ?? previous;
            frames[frame] = previous;
        }

        // the CON advances a frame once its delay counter, kept in 120Hz tics, passes the delay
        int delay = actionCommand.Delay ?? 0;
        float frameSeconds = frameCount > 1 ? (delay / ConTicsPerGameTic + 1) / GameTicsPerSecond : 0f;

        animation = new SpriteAnimationInfo(frames, frameSeconds);
        return true;
    }
}
