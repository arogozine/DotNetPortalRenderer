using RenderingEngine.Engine;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    public class MirrorViewTests
    {
        private static void AssertClose(Vector2 expected, Vector2 actual)
        {
            Assert.Equal(expected.X, actual.X, 0.001f);
            Assert.Equal(expected.Y, actual.Y, 0.001f);
        }

        private static MirrorView CreateView(Vector2 a, Vector2 b, MirrorView? parent = null)
        {
            Matrix3x2 transform = MirrorView.CreateReflection(a, b, parent?.Transform ?? Matrix3x2.Identity);

            return new MirrorView(parent is null ? 1 : 2, parent, transform);
        }

        [Fact]
        public void CreateReflection_VerticalMirror_ReflectsAcrossTheLine()
        {
            Matrix3x2 t = MirrorView.CreateReflection(new Vector2(10, 0), new Vector2(10, 5), Matrix3x2.Identity);

            AssertClose(new Vector2(16, 3), Vector2.Transform(new Vector2(4, 3), t));
        }

        [Fact]
        public void CreateReflection_DiagonalMirror_SwapsTheCoordinates()
        {
            Matrix3x2 t = MirrorView.CreateReflection(new Vector2(0, 0), new Vector2(4, 4), Matrix3x2.Identity);

            AssertClose(new Vector2(0, 2), Vector2.Transform(new Vector2(2, 0), t));
        }

        [Fact]
        public void CreateReflection_PointsOnTheMirror_StayFixed()
        {
            Vector2 a = new(3, -2), b = new(11, 6);
            Matrix3x2 t = MirrorView.CreateReflection(a, b, Matrix3x2.Identity);

            AssertClose(a, Vector2.Transform(a, t));
            AssertClose(b, Vector2.Transform(b, t));
            AssertClose(new Vector2(7, 2), Vector2.Transform(new Vector2(7, 2), t));
        }

        [Fact]
        public void CreateReflection_ReflectionReversesWinding()
        {
            Matrix3x2 t = MirrorView.CreateReflection(new Vector2(0, 0), new Vector2(0, 5), Matrix3x2.Identity);

            Assert.True(t.GetDeterminant() < 0f);
        }

        [Fact]
        public void CreateReflection_TwoParallelMirrors_TranslateByTwiceTheirDistance()
        {
            // The first mirror is the line x = 10. Looking from that view, the facing mirror (x = 0) is seen at x = 20.
            MirrorView first = CreateView(new Vector2(10, 0), new Vector2(10, 5));
            MirrorView second = CreateView(new Vector2(20, 0), new Vector2(20, 5), first);

            AssertClose(new Vector2(23, 2), Vector2.Transform(new Vector2(3, 2), second.Transform));
            Assert.True(second.Transform.GetDeterminant() > 0f);
        }

        [Fact]
        public void Flipped_FollowsTheParityOfTheReflections()
        {
            MirrorView first = CreateView(new Vector2(10, 0), new Vector2(10, 5));
            MirrorView second = CreateView(new Vector2(20, 0), new Vector2(20, 5), first);

            Assert.True(first.Flipped);
            Assert.Equal(1, first.ReflectionCount);
            Assert.False(second.Flipped);
            Assert.Equal(2, second.ReflectionCount);
        }

        [Fact]
        public void InverseTransform_UndoesTheTransform()
        {
            MirrorView first = CreateView(new Vector2(1, 1), new Vector2(9, 4));
            MirrorView second = CreateView(new Vector2(-3, 8), new Vector2(5, -2), first);
            Vector2 p = new(6.5f, -3.25f);

            AssertClose(p, Vector2.Transform(Vector2.Transform(p, second.Transform), second.InverseTransform));
        }
    }
}
