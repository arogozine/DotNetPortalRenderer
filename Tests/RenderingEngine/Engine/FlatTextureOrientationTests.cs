using RenderingEngine.Engine;
using SoftwareRendererModels;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    public class FlatTextureOrientationTests
    {
        private const int Width = 64;
        private const int Height = 32;
        private const float TexelSize = 2f;
        private const float XPan = 21.5f;
        private const float YPan = 9.25f;

        private static int Mod(int value, int length) => (value % length + length) % length;

        // Build: (u, v) = swap/flip(geometry) + panning, flips never negate the panning.
        // The sampler's bitmap is the Build tile seen through the engine's mirrored world: column = floor(-u), row = floor(-v).
        private static (int Row, int Col) BuildReference(TextureRenderingOptions options, float frameX, float frameY)
        {
            float geometryU = -frameX / TexelSize;
            float geometryV = -frameY / TexelSize;

            bool swap = options.HasFlag(TextureRenderingOptions.SwapXY);
            float flipX = options.HasFlag(TextureRenderingOptions.FlipX) ? -1f : 1f;
            float flipY = options.HasFlag(TextureRenderingOptions.FlipY) ? -1f : 1f;

            float u = flipX * (swap ? geometryV : geometryU) + XPan;
            float v = flipY * (swap ? geometryU : geometryV) + YPan;

            return (Mod((int)MathF.Floor(-v), Height), Mod((int)MathF.Floor(-u), Width));
        }

        // Mirrors the renderer: bitmap flips, transpose for SwapXY, offsets exchanged and added before the index is floored
        private static (int Row, int Col) EngineSample(TextureRenderingOptions options, float samplerX, float samplerY)
        {
            (float xOffset, float yOffset, XyOpts opts) = FlatTextureOrientation.ResolveBuild(options, XPan, YPan);

            bool swap = opts.HasFlag(XyOpts.SwapXY);

            if (swap)
            {
                (xOffset, yOffset) = (yOffset, xOffset);
            }

            int x1 = (int)MathF.Floor(samplerX / TexelSize + xOffset);
            int y1 = (int)MathF.Floor(samplerY / TexelSize + yOffset);

            int row = swap ? Mod(x1, Height) : Mod(y1, Height);
            int col = swap ? Mod(y1, Width) : Mod(x1, Width);

            if (opts.HasFlag(XyOpts.FlipX))
            {
                col = Width - 1 - col;
            }

            if (opts.HasFlag(XyOpts.FlipY))
            {
                row = Height - 1 - row;
            }

            return (row, col);
        }

        public static TheoryData<int> AllFlipSwapCombinations()
        {
            var data = new TheoryData<int>();

            for (int i = 0; i < 8; i++)
            {
                data.Add(i);
            }

            return data;
        }

        private static TextureRenderingOptions ToOptions(int combination, bool aligned)
        {
            var options = TextureRenderingOptions.None;

            if ((combination & 1) != 0)
            {
                options |= TextureRenderingOptions.FlipX;
            }

            if ((combination & 2) != 0)
            {
                options |= TextureRenderingOptions.FlipY;
            }

            if ((combination & 4) != 0)
            {
                options |= TextureRenderingOptions.SwapXY;
            }

            return aligned ? options | TextureRenderingOptions.AlignWithFirstWall : options;
        }

        [Theory]
        [MemberData(nameof(AllFlipSwapCombinations))]
        public void ResolveBuild_WorldAlignedMatchesBuildMapping(int combination)
        {
            TextureRenderingOptions options = ToOptions(combination, aligned: false);

            for (float x = -97.31f; x < 100f; x += 7.73f)
            {
                for (float y = -61.137f; y < 100f; y += 5.317f)
                {
                    Assert.Equal(BuildReference(options, x, y), EngineSample(options, x, y));
                }
            }
        }

        [Theory]
        [MemberData(nameof(AllFlipSwapCombinations))]
        public void ResolveBuild_WallAlignedMatchesBuildMapping(int combination)
        {
            TextureRenderingOptions options = ToOptions(combination, aligned: true);

            for (float x = -97.31f; x < 100f; x += 7.73f)
            {
                for (float y = -61.137f; y < 100f; y += 5.317f)
                {
                    // The aligned frame is (along the wall, perpendicular); Build's geometry runs along the wall opposite to the world frame
                    Assert.Equal(BuildReference(options, -x, y), EngineSample(options, x, y));
                }
            }
        }

        [Theory]
        [InlineData(10f, 0f)]
        [InlineData(-10f, 0f)]
        [InlineData(0f, 10f)]
        [InlineData(0f, -10f)]
        [InlineData(7f, 3f)]
        [InlineData(-7f, 3f)]
        [InlineData(7f, -3f)]
        [InlineData(-7f, -3f)]
        public void WallAlignmentAngle_WallDirectionBecomesRotatedXAxis(float dx, float dy)
        {
            (float sin, float cos) = MathF.SinCos(FlatTextureOrientation.WallAlignmentAngle(dx, dy));

            float alongWall = dx * cos - dy * sin;
            float perpendicular = dx * sin + dy * cos;

            Assert.Equal(MathF.Sqrt(dx * dx + dy * dy), alongWall, 3);
            Assert.Equal(0f, perpendicular, 3);
        }

        [Fact]
        public void ResolveBuild_FlipsDoNotNegatePanningOfTheOtherAxis()
        {
            (float xOffset, float yOffset, _) = FlatTextureOrientation.ResolveBuild(TextureRenderingOptions.FlipX, XPan, YPan);

            Assert.Equal(XPan, xOffset);
            Assert.Equal(-YPan, yOffset);
        }
    }
}
