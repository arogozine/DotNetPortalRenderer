using BuildAssetLoader.Con;
using RenderingEngine.MapLoader;

namespace Tests.RenderingEngine.MapLoader
{
    // AI Assisted
    public class GrpReaderSpriteAngleTests
    {
        private static ActionCommand Action(int? startFrame, int? frames, int? viewType, int? increment = 1, int? delay = 0) =>
            new("TEST", startFrame, frames, viewType, increment, delay);

        private static GrpReader.SpriteAnimationInfo Determine(int startSprite, ActionCommand action, Func<int, bool>? hasTile = null)
        {
            Assert.True(GrpReader.DetermineSpriteAngles(startSprite, action, hasTile ?? (static _ => true), out var animation));
            return animation;
        }

        [Fact]
        public void DetermineSpriteAngles_FiveViewAction_ListsEightAnglesClockwiseFromTheFront()
        {
            var animation = Determine(100, Action(0, 1, 5));

            GrpReader.SpriteAngleRotation[] views = Assert.Single(animation.Frames);
            Assert.Equal([100, 101, 102, 103, 104, 103, 102, 101], views.Select(static x => x.Sprite));
            Assert.Equal([false, false, false, false, false, true, true, true], views.Select(static x => x.Flipped));

            for (int i = 0; i < views.Length; i++)
            {
                Assert.Equal(i * MathF.PI / 4, views[i].Angle!.Value, 1e-5f);
            }
        }

        [Fact]
        public void DetermineSpriteAngles_FourTileSixteenViewAction_MirrorsSecondQuarterOfEachHalfTurn()
        {
            var animation = Determine(40, Action(0, 1, 4));

            GrpReader.SpriteAngleRotation[] views = Assert.Single(animation.Frames);
            Assert.Equal(16, views.Length);
            Assert.Equal([false, false, false, false, true, true, true, true, false, false, false, false, true, true, true, true],
                views.Select(static x => x.Flipped));
        }

        [Fact]
        public void DetermineSpriteAngles_StartFrame_OffsetsEveryTile()
        {
            var animation = Determine(100, Action(30, 1, 5));

            Assert.Equal(130, animation.Frames[0][0].Sprite);
        }

        [Fact]
        public void DetermineSpriteAngles_NegativeStartFrame_OffsetsBeforeTheBaseTile()
        {
            var animation = Determine(100, Action(-2, 1, 5));

            Assert.Equal(98, animation.Frames[0][0].Sprite);
        }

        [Fact]
        public void DetermineSpriteAngles_ViewsWithoutArt_AreSkippedInsteadOfBorrowingAnotherFrame()
        {
            // the screaming lizman only has art for its front view: tiles 2151 to 2154 are empty
            var animation = Determine(2150, Action(0, 1, 5), static tile => tile == 2150);

            GrpReader.SpriteAngleRotation view = Assert.Single(Assert.Single(animation.Frames));
            Assert.Equal(2150, view.Sprite);
            Assert.False(view.Flipped);
        }

        [Fact]
        public void DetermineSpriteAngles_PartialArt_KeepsTheAnglesThatExist()
        {
            // tiles 0, 1 and 4 exist, so angles 0, 45, 180 and the mirrored 315 (which reuses tile 1)
            var animation = Determine(0, Action(0, 1, 5), static tile => tile is 0 or 1 or 4);

            GrpReader.SpriteAngleRotation[] views = Assert.Single(animation.Frames);
            Assert.Equal([0, 1, 4, 1], views.Select(static x => x.Sprite));
            Assert.Equal([false, false, false, true], views.Select(static x => x.Flipped));
        }

        [Fact]
        public void DetermineSpriteAngles_NoArtAnywhere_ReturnsFalse()
        {
            Assert.False(GrpReader.DetermineSpriteAngles(10, Action(0, 2, 5), static _ => false, out var animation));
            Assert.Null(animation);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(6)]
        [InlineData(10)]
        [InlineData(-3)]
        public void DetermineSpriteAngles_ViewTypeWithoutAngles_ReturnsFalse(int? viewType)
        {
            Assert.False(GrpReader.DetermineSpriteAngles(10, Action(0, 1, viewType), static _ => true, out _));
        }

        [Fact]
        public void DetermineSpriteAngles_MultipleFrames_StepsByOneFramesWorthOfTiles()
        {
            var animation = Determine(100, Action(0, 3, 5));

            Assert.Equal(3, animation.Frames.Length);
            Assert.Equal([100, 105, 110], animation.Frames.Select(static x => x[0].Sprite));
        }

        [Fact]
        public void DetermineSpriteAngles_IncrementOfTwo_SkipsEveryOtherFrame()
        {
            var animation = Determine(100, Action(0, 3, 8, increment: 2));

            Assert.Equal([100, 116, 132], animation.Frames.Select(static x => x[0].Sprite));
        }

        [Fact]
        public void DetermineSpriteAngles_NegativeIncrement_PlaysFramesBackwards()
        {
            var animation = Determine(100, Action(0, 3, 5, increment: -1));

            Assert.Equal([100, 95, 90], animation.Frames.Select(static x => x[0].Sprite));
        }

        [Fact]
        public void DetermineSpriteAngles_ZeroIncrement_StaysOnTheFirstFrame()
        {
            var animation = Determine(100, Action(0, 4, 5, increment: 0));

            Assert.Single(animation.Frames);
            Assert.Equal(0f, animation.FrameSeconds);
        }

        [Fact]
        public void DetermineSpriteAngles_FrameWithoutArt_RepeatsThePreviousFrame()
        {
            // frame 1 (tiles 105 to 109) is empty
            var animation = Determine(100, Action(0, 3, 5), static tile => tile is < 105 or >= 110);

            Assert.Equal(3, animation.Frames.Length);
            Assert.Same(animation.Frames[0], animation.Frames[1]);
            Assert.Equal(110, animation.Frames[2][0].Sprite);
        }

        [Fact]
        public void DetermineSpriteAngles_LeadingFrameWithoutArt_UsesTheFirstFrameThatHasArt()
        {
            var animation = Determine(100, Action(0, 2, 5), static tile => tile >= 105);

            Assert.Same(animation.Frames[1], animation.Frames[0]);
            Assert.Equal(105, animation.Frames[0][0].Sprite);
        }

        [Theory]
        [InlineData(0, 1.0f / 30)]
        [InlineData(3, 1.0f / 30)]
        [InlineData(4, 2.0f / 30)]
        [InlineData(8, 3.0f / 30)]
        public void DetermineSpriteAngles_Delay_SetsFrameDurationInGameTics(int delay, float expectedSeconds)
        {
            var animation = Determine(100, Action(0, 4, 5, delay: delay));

            Assert.Equal(expectedSeconds, animation.FrameSeconds, 1e-6f);
        }

        [Fact]
        public void DetermineSpriteAngles_SingleFrame_DoesNotAnimate()
        {
            var animation = Determine(100, Action(0, 1, 5, delay: 8));

            Assert.Equal(0f, animation.FrameSeconds);
        }
    }
}
