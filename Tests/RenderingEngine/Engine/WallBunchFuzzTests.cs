using RenderingEngine.Engine;
using SoftwareRendererModels;
using System.Numerics;
using Xunit.Abstractions;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    [Collection("MirrorPools")] // AI Assisted: shares the static object pools with the renderer tests
    public class WallBunchFuzzTests(ITestOutputHelper output)
    {
        private const int Width = WallTestFactory.Width;

        private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);

        private static bool Crosses(Vector2 p, Vector2 q, Vector2 r, Vector2 s)
        {
            if (p == r || p == s || q == r || q == s)
            {
                return false;
            }

            Vector2 d1 = q - p;
            Vector2 d2 = s - r;
            float d1r = Cross(d1, r - p), d1s = Cross(d1, s - p);
            float d2p = Cross(d2, p - r), d2q = Cross(d2, q - r);
            return d1r * d1s <= 0 && d2p * d2q <= 0;
        }

        private static float? DepthAtColumn(RenderableWall wall, int column)
        {
            float dx = (column + 0.5f - (Width / 2f)) / (Width / 2f);
            Vector2 p = wall.PointA;
            Vector2 e = wall.PointB - p;
            float denom = e.X - (dx * e.Y);

            if (MathF.Abs(denom) < 1e-6f)
            {
                return null;
            }

            float s = ((dx * p.Y) - p.X) / denom;
            return s is < 0f or > 1f ? null : p.Y + (s * e.Y);
        }

        private static List<(Vector2 a, Vector2 b, int chain)> Generate(Random rng)
        {
            var segs = new List<(Vector2 a, Vector2 b, int chain)>();
            int chains = rng.Next(2, 6);

            for (int c = 0; c < chains; c++)
            {
                int length = rng.Next(1, 5);
                Vector2 cur = new(rng.NextSingle() * 24f - 12f, 3f + rng.NextSingle() * 25f);
                float angle = cur.X / cur.Y;

                for (int i = 0; i < length; i++)
                {
                    float nextAngle = angle + 0.1f + rng.NextSingle() * 0.5f;
                    float y = Math.Clamp(cur.Y + rng.NextSingle() * 12f - 6f, 3f, 30f);
                    Vector2 next = new(nextAngle * y, y);

                    bool bad = segs.Any(o => Crosses(cur, next, o.a, o.b));
                    if (bad)
                    {
                        break;
                    }

                    segs.Add((cur, next, c));
                    cur = next;
                    angle = nextAngle;
                }
            }

            return segs;
        }

        [Fact]
        public void DetermineWallsToRender_RandomNonIntersectingWalls_NeverDrawsFarBeforeNear()
        {
            var rng = new Random(12345);
            var player = new PortalPlayerSnapshot { Sin = 1f, Cos = 0f, X = 0f, Y = 0f, Z = 0f };
            int trials = 0, violatingTrials = 0, orderDependent = 0;
            string? firstViolation = null;

            for (int t = 0; t < 20000; t++)
            {
                var segs = Generate(rng);
                if (segs.Count < 2)
                {
                    continue;
                }

                trials++;
                string[] results = new string[3];

                for (int pass = 0; pass < 3; pass++)
                {
                    var shuffled = pass == 0 ? segs : segs.OrderBy(_ => rng.Next()).ToList();
                    RenderableSector sector = WallTestFactory.CreateSector(wallCount: shuffled.Count);
                    var walls = new RenderableWall[shuffled.Count];

                    for (int i = 0; i < shuffled.Count; i++)
                    {
                        walls[i] = WallTestFactory.AddWall(sector, i, shuffled[i].a, shuffled[i].b);
                    }

                    var entry = new NeighborsToRender();
                    entry.Initialize(sector);
                    RenderableWall[] ordered = WallTestFactory.CreateHelper()
                        .DetermineWallsToRender(sector, [], entry, player, frame: 1).ToArray();
                    bool violated = false;
                    for (int i = 0; i < ordered.Length && !violated; i++)
                    {
                        for (int j = i + 1; j < ordered.Length && !violated; j++)
                        {
                            int lo = Math.Max(ordered[i].XLeft, ordered[j].XLeft);
                            int hi = Math.Min(ordered[i].XRight, ordered[j].XRight);

                            for (int x = lo; x <= hi; x++)
                            {
                                float? di = DepthAtColumn(ordered[i], x);
                                float? dj = DepthAtColumn(ordered[j], x);

                                if (di is not null && dj is not null && dj < di - 0.01f)
                                {
                                    violated = true;
                                    firstViolation ??= $"trial {t}: {string.Join(" ; ", shuffled.Select(s => $"({s.a.X:F2},{s.a.Y:F2})-({s.b.X:F2},{s.b.Y:F2})"))} | later wall nearer at column {x}";
                                    break;
                                }
                            }
                        }
                    }

                    if (violated && pass == 0)
                    {
                        violatingTrials++;
                    }

                    results[pass] = string.Join(",", ordered.Select(w => $"{w.PointA.X:F3}/{w.PointA.Y:F3}"));
                }

                if (results[0] != results[1] || results[0] != results[2])
                {
                    orderDependent++;
                }
            }

            output.WriteLine($"trials={trials} violating={violatingTrials} inputOrderDependentOutput={orderDependent}");
            output.WriteLine(firstViolation ?? "none");
            Assert.Equal(0, violatingTrials);
        }
    }
}
