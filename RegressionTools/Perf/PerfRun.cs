using RenderingEngine.Snapshot;
using RenderingEngine;
using RenderingEngine.Rendering;
using System.Diagnostics;
using Loading;
using RenderingEngine.Rendering.Textures;

namespace RegressionTools;

// AI Assisted
/// <summary>the timings of one map, in microseconds per frame</summary>
/// <param name="Frame">median over the rounds of the mean frame</param>
/// <param name="FrameNoise">interquartile range of the rounds, as a fraction of the median</param>
/// <param name="Sprites">as <paramref name="Frame"/>, for the sprites and transparent walls only</param>
/// <param name="SpritesHeavy">the 95th percentile view of the sprite stage, to show the crowded places</param>
internal readonly record struct MapTimings(
    string Map, int Views, double Frame, double FrameNoise, double Sprites, double SpritesNoise, double SpritesHeavy);

// AI Assisted
// Renders fixed views of real maps over and over and times them.
internal static unsafe class PerfRun
{
    private const int Width = 640;
    private const int Height = 400;
    private const int AngleSteps = 16;
    private const float AnimationSeconds = 0.7f;

    private sealed class MapRun
    {
        public required string Map { get; init; }
        public required PortalRenderer Renderer { get; init; }
        public required FrameSnapshot Snapshot { get; init; }
        public required Eye[] Views { get; init; }
        public required double[] FrameRounds { get; init; }
        public required double[] SpriteRounds { get; init; }
        // [view][round]
        public required double[][] SpriteViews { get; init; }
    }

    public static MapTimings[] Measure(IReadOnlyList<Arguments> maps, int warmupRounds, int rounds)
    {
        MapRun[] runs = maps.Select(map => Load(map, rounds)).ToArray();

        try
        {
            for (int round = -warmupRounds; round < rounds; round++)
            {
                // every map is timed in every round, so that a slow spell of the machine is shared between them
                foreach (MapRun run in runs)
                {
                    RenderRound(run, round);
                }

                Console.Write(round < 0 ? "w" : ".");
            }

            Console.WriteLine();

            return runs.Select(Summarize).ToArray();
        }
        finally
        {
            foreach (MapRun run in runs)
            {
                run.Renderer.Dispose();
            }
        }
    }

    private static MapRun Load(Arguments arguments, int rounds)
    {
        var session = new GameSession(GameLoader.Load(arguments));
        PortalRenderer renderer = PortalRenderer.Create(session.ResourceType, session.Map, new TextureStore(), Width, Height);
        var snapshot = new FrameSnapshot();
        session.CaptureInto(snapshot);
        snapshot.AnimationSeconds = AnimationSeconds;

        Eye[] views = Viewpoints.Of(session)
            .SelectMany(static place => Enumerable.Range(0, AngleSteps).Select(step =>
            {
                float angle = MathF.Tau * step / AngleSteps;
                (float sin, float cos) = MathF.SinCos(angle);

                return new Eye
                {
                    Sin = sin, Cos = cos, X = place.X, Y = place.Y, Z = place.Z, Sector = place.Sector,
                    Angle = angle, Yaw = 0f
                };
            }))
            .Where(view => CanDraw(renderer, snapshot, view))
            .ToArray();

        return new MapRun
        {
            Map = arguments.Map,
            Renderer = renderer,
            Snapshot = snapshot,
            Views = views,
            FrameRounds = new double[rounds],
            SpriteRounds = new double[rounds],
            SpriteViews = views.Select(_ => new double[rounds]).ToArray()
        };
    }

    // the frame hashes report the views that fail, here they are left out
    private static bool CanDraw(PortalRenderer renderer, FrameSnapshot snapshot, Eye view)
    {
        snapshot.Eye = view;

        try
        {
            _ = renderer.DrawFrame(snapshot);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static void RenderRound(MapRun run, int round)
    {
        double microseconds = 1_000_000.0 / Stopwatch.Frequency;
        long frameTicks = 0;
        long spriteTicks = 0;

        for (int i = 0; i < run.Views.Length; i++)
        {
            run.Snapshot.Eye = run.Views[i];

            long start = Stopwatch.GetTimestamp();
            _ = run.Renderer.DrawFrame(run.Snapshot);
            frameTicks += Stopwatch.GetTimestamp() - start;
            spriteTicks += run.Renderer.SpriteStageTicks;

            if (round >= 0)
            {
                run.SpriteViews[i][round] = run.Renderer.SpriteStageTicks * microseconds;
            }
        }

        if (round >= 0)
        {
            run.FrameRounds[round] = frameTicks * microseconds / run.Views.Length;
            run.SpriteRounds[round] = spriteTicks * microseconds / run.Views.Length;
        }
    }

    private static MapTimings Summarize(MapRun run)
    {
        (double frame, double frameNoise) = MedianAndNoise(run.FrameRounds);
        (double sprites, double spritesNoise) = MedianAndNoise(run.SpriteRounds);

        double[] views = run.SpriteViews.Select(static rounds => MedianAndNoise(rounds).Median).Order().ToArray();

        return new MapTimings(run.Map, views.Length, frame, frameNoise, sprites, spritesNoise, Quantile(views, 0.95));
    }

    private static (double Median, double Noise) MedianAndNoise(double[] values)
    {
        double[] sorted = values.Order().ToArray();
        double median = Quantile(sorted, 0.5);
        double noise = median > 0 ? (Quantile(sorted, 0.75) - Quantile(sorted, 0.25)) / median : 0;

        return (median, noise);
    }

    private static double Quantile(double[] sorted, double quantile)
    {
        double position = quantile * (sorted.Length - 1);
        int below = (int)position;
        int above = Math.Min(below + 1, sorted.Length - 1);

        return sorted[below] + ((sorted[above] - sorted[below]) * (position - below));
    }
}
