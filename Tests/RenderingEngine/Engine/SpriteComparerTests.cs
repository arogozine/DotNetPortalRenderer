using RenderingEngine.Engine;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    public class SpriteComparerTests
    {
        private static RenderableBasicSprite Sprite(float x, float depth, float sortHeight = 0f) => new()
        {
            Sprite = new Sprite { Id = 1, Location = default, Angle = 0f, Height = 0f, Texture = null! },
            Rotated = new Vector2(x, depth),
            SortHeight = sortHeight
        };

        private static RenderableFloorSprite FloorSprite(float depth, float sortHeight) => new()
        {
            Sprite = new FloorSprite { Id = 2, Location = default, Angle = 0f, Height = 0f, Texture = null! },
            Rotated = new Vector2(0f, depth),
            SortHeight = sortHeight
        };

        [Fact]
        public void Compare_FartherSprite_IsDrawnFirst()
        {
            Assert.True(SpriteComparer.Instance.Compare(Sprite(0f, 20f), Sprite(0f, 10f)) < 0);
            Assert.True(SpriteComparer.Instance.Compare(Sprite(0f, 10f), Sprite(0f, 20f)) > 0);
        }

        [Fact]
        public void Compare_SidewaysOffset_DoesNotAffectDepthOrder()
        {
            Assert.True(SpriteComparer.Instance.Compare(Sprite(500f, 10f), Sprite(0f, 20f)) > 0);
        }

        [Fact]
        public void Compare_CentreBehindThePlayer_IsNearest()
        {
            Assert.True(SpriteComparer.Instance.Compare(FloorSprite(-5f, 1f), Sprite(0f, 1f)) > 0);
        }

        [Fact]
        public void Compare_EqualDepth_SpriteClosestToEyeHeightIsDrawnLast()
        {
            RenderableFloorSprite lower = FloorSprite(10f, 8f);
            RenderableFloorSprite nearEye = FloorSprite(10f, 1f);

            Assert.True(SpriteComparer.Instance.Compare(lower, nearEye) < 0);
            Assert.True(SpriteComparer.Instance.Compare(nearEye, lower) > 0);
        }

        [Fact]
        public void Compare_EqualDepthAndHeight_IsEqual()
        {
            Assert.Equal(0, SpriteComparer.Instance.Compare(Sprite(1f, 10f, 2f), Sprite(9f, 10f, 2f)));
        }
    }
}
