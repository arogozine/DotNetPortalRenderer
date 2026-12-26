using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using Tooling;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Flats;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Threading;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Flats;

// AI Assisted
// a floor or ceiling column covers rows [from, to), whether it is drawn alone or as part of a vector wide group
public unsafe class FlatPassCoverageTests
{
    private const int Width = 64;
    private const int Height = 200;
    private const uint Untouched = 0xDEADBEEF;

    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(true, 2, true)]
    [InlineData(true, 0, false)]
    [InlineData(true, 2, false)]
    [InlineData(false, 0, true)]
    [InlineData(false, 2, true)]
    [InlineData(false, 0, false)]
    [InlineData(false, 2, false)]
    public void RenderFlat_CoversExactlyFromToRows(bool floor, int stagger, bool oneColumnAtATime)
    {
        AlignedMemoryPool memoryPool = AlignedMemoryPool.GeneratePool(Width, (int)MemoryPoolBucket.Buffer + Height + 1);
        DynamicAlignedMemoryPool spriteCachePool = DynamicAlignedMemoryPool.GeneratePool(Width, (int)SpriteCachePoolBucket.WindowBottom + 1);

        AlignedMemoryPool rowDistancePool = AlignedMemoryPool.GeneratePool(Height + Vector<float>.Count, 1);
        float* rowDistances = (float*)rowDistancePool.GetBucketPtr(0);

        try
        {
            FrameResources resources = new()
            {
                PixelWidth = Width,
                PixelHeight = Height,
                Buffer = memoryPool.GetBucketPtr(MemoryPoolBucket.Buffer),
                MemoryPool = memoryPool,
                RowDistances = rowDistances,
                SpriteCacheMemoryPool = spriteCachePool,
                WallFrames = new WallFrameBuffer(),
                SpriteFrames = new SpriteFrameBuffer(),
                Textures = new TextureStore(),
                Assets = new AssetStore()
            };

            for (int y = 0; y < Height; y++)
            {
                int lower = (Height / 2) - y;
                rowDistances[y] = Height / (float)(lower == 0 ? 1 : lower);
            }

            int* ceilingStart = memoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
            int* wallStart = memoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallStartClamped);
            int* wallEnd = memoryPool.GetBucketPtr<int>(MemoryPoolBucket.WallEndClamped);
            int* floorEnd = memoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

            memoryPool.GetBucket<RenderColumnStatus>(MemoryPoolBucket.RenderColumnStatus).Fill(RenderColumnStatus.Calculated | RenderColumnStatus.NewRender);

            var from = new int[Width];
            var to = new int[Width];

            for (int x = 0; x < Width; x++)
            {
                int offset = (x & 3) * stagger;
                from[x] = (floor ? 120 : 10) + offset;
                to[x] = (floor ? 180 : 70) - offset;

                ceilingStart[x] = floor ? 0 : from[x];
                wallStart[x] = floor ? 0 : to[x];
                wallEnd[x] = floor ? from[x] : Height - 1;
                floorEnd[x] = floor ? to[x] : Height - 1;
            }

            var screen = new Span<uint>(resources.Buffer, Width * Height);
            screen.Fill(Untouched);

            using var thread = new RenderThreadState(Width, new WallHelper(Width, Height, resources.WallFrames));
            var flats = new FlatPass(resources, new DoomRules(resources));
            var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64f, Y = 64f, Z = 41f };
            flats.BeginFrame(player);

            RenderableSector sector = CreateSector();
            int step = oneColumnAtATime ? 1 : Width;

            for (int x = 0; x < Width; x += step)
            {
                if (floor)
                {
                    flats.RenderFloorVector(player, sector, x, x + step - 1, thread.Scratch);
                }
                else
                {
                    flats.RenderCeilingVector(player, sector, x, x + step - 1, thread.Scratch);
                }
            }

            var wrong = new List<string>();

            for (int x = 0; x < 4; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    bool written = screen[(y * Width) + x] != Untouched;
                    bool expected = y >= from[x] && y < to[x];

                    if (written != expected)
                    {
                        wrong.Add($"column {x} [{from[x]}, {to[x]}): row {y} {(written ? "written" : "skipped")}");
                    }
                }
            }

            Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
        }
        finally
        {
            spriteCachePool.Dispose();
            memoryPool.Dispose();
            rowDistancePool.Dispose();
        }
    }

    private static RenderableSector CreateSector()
    {
        var sector = new SectorBuilder
        {
            Id = 0,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = Solid(BGRA.Green),
            CeilingTexture = Solid(BGRA.Blue),
            FloorShade = 255,
            CeilingShade = 255
        };

        sector.Walls.Add(new LineBuilder
        {
            Id = 0,
            PointA = new LineVector(0, Vector2.Zero),
            PointB = new LineVector(1, new Vector2(128, 0)),
            SectorTo = null,
            UpperTexture = null,
            MiddleTexture = Solid(BGRA.White),
            LowerTexture = null,
            UpperShade = 255,
            LowerShade = 255,
            IsMirror = false
        });

        return TestSectors.Parse(sector.Build());
    }
}
