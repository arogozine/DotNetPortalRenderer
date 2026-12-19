using RenderingEngine.Engine;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    public class FloorSpritePlaneTests
    {
        private readonly SpriteHelper helper = new(WallTestFactory.Width, WallTestFactory.Height);

        private static RenderableFloorSprite Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool oneSided = false, bool fromBelow = false)
        {
            return new RenderableFloorSprite
            {
                Sprite = new FloorSprite
                {
                    Id = 1,
                    Location = default,
                    Angle = 0f,
                    Height = 0f,
                    Texture = null!,
                    OneSided = oneSided,
                    VisibleFromBelow = fromBelow
                },
                R1 = a,
                R2 = b,
                R3 = c,
                R4 = d
            };
        }

        // camera space is (side, depth)
        private static RenderableFloorSprite Square(float side, float depth, float half, bool oneSided = false, bool fromBelow = false) =>
            Quad(new(side - half, depth - half), new(side + half, depth - half), new(side - half, depth + half), new(side + half, depth + half), oneSided, fromBelow);

        [Fact]
        public void CalculateFloorPlane_QuadInFront_IsVisibleWithColumnRange()
        {
            RenderableFloorSprite sprite = Square(0f, 10f, 2f);

            helper.CalculateFloorPlane(sprite, -1f, 0f);

            Assert.True(sprite.IntersectsView);
            Assert.InRange(sprite.PointCount, 3, RenderableFloorSprite.MaxPoints);
            Assert.InRange(sprite.XLeft, 0, sprite.XRight);
            Assert.InRange(sprite.XRight, sprite.XLeft, WallTestFactory.Width - 1);
        }

        [Fact]
        public void CalculateFloorPlane_QuadCoveringTheViewWithAllEdgesOutside_IsVisible()
        {
            RenderableFloorSprite sprite = Square(0f, 50f, 1000f);

            helper.CalculateFloorPlane(sprite, -1f, 0f);

            Assert.True(sprite.IntersectsView);
            Assert.Equal(0, sprite.XLeft);
            Assert.Equal(WallTestFactory.Width - 1, sprite.XRight);
        }

        [Fact]
        public void CalculateFloorPlane_QuadBehindPlayer_IsNotVisible()
        {
            RenderableFloorSprite sprite = Square(0f, -10f, 2f);

            helper.CalculateFloorPlane(sprite, -1f, 0f);

            Assert.False(sprite.IntersectsView);
        }

        [Fact]
        public void CalculateFloorPlane_QuadOutsideTheSideOfTheView_IsNotVisible()
        {
            RenderableFloorSprite sprite = Square(100f, 10f, 2f);

            helper.CalculateFloorPlane(sprite, -1f, 0f);

            Assert.False(sprite.IntersectsView);
        }

        [Fact]
        public void CalculateFloorPlane_QuadAtEyeHeight_IsNotVisible()
        {
            RenderableFloorSprite sprite = Square(0f, 10f, 2f);

            helper.CalculateFloorPlane(sprite, 0f, 0f);

            Assert.False(sprite.IntersectsView);
        }

        [Fact]
        public void CalculateFloorPlane_StaleVisibilityFromPreviousFrame_IsReset()
        {
            RenderableFloorSprite sprite = Square(0f, 10f, 2f);
            helper.CalculateFloorPlane(sprite, -1f, 0f);

            helper.CalculateFloorPlane(sprite, 0f, 0f);

            Assert.False(sprite.IntersectsView);
            Assert.Equal(0, sprite.PointCount);
        }

        [Theory]
        [InlineData(-1f, false, true)]
        [InlineData(1f, false, false)]
        [InlineData(-1f, true, false)]
        [InlineData(1f, true, true)]
        public void CalculateFloorPlane_OneSided_IsVisibleFromTheSelectedSideOnly(float yFloor, bool fromBelow, bool expected)
        {
            RenderableFloorSprite sprite = Square(0f, 10f, 2f, oneSided: true, fromBelow: fromBelow);

            helper.CalculateFloorPlane(sprite, yFloor, 0f);

            Assert.Equal(expected, sprite.IntersectsView);
        }

        [Theory]
        [InlineData(-1f)]
        [InlineData(1f)]
        public void CalculateFloorPlane_TwoSided_IsVisibleFromBothSides(float yFloor)
        {
            RenderableFloorSprite sprite = Square(0f, 10f, 2f);

            helper.CalculateFloorPlane(sprite, yFloor, 0f);

            Assert.True(sprite.IntersectsView);
        }
    }
}
