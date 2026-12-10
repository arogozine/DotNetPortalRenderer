using RenderingEngine.Engine;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    public class MirrorViewRegistryTests
    {
        private static Line Mirror(int id, float x) => MirrorTestFactory.CreateLine(id, new Vector2(x, 0), new Vector2(x, 5), mirror: true);

        [Fact]
        public void GetView_SameParentAndMirror_ReturnsTheSameView()
        {
            var registry = new MirrorViewRegistry();

            Assert.Same(registry.GetView(null, Mirror(0, 10)), registry.GetView(null, Mirror(0, 10)));
        }

        [Fact]
        public void GetView_DifferentMirrors_GetDifferentIds()
        {
            var registry = new MirrorViewRegistry();

            Assert.NotEqual(registry.GetView(null, Mirror(0, 10)).Id, registry.GetView(null, Mirror(1, 20)).Id);
        }

        [Fact]
        public void GetView_SameMirrorFromDifferentViews_GetsDifferentViews()
        {
            var registry = new MirrorViewRegistry();
            MirrorView real = registry.GetView(null, Mirror(0, 10));

            MirrorView fromReal = registry.GetView(null, Mirror(1, 20));
            MirrorView fromReflection = registry.GetView(real, Mirror(1, 20));

            Assert.NotSame(fromReal, fromReflection);
            Assert.Equal(2, fromReflection.ReflectionCount);
        }

        [Fact]
        public void GetView_ChildTransformComposesTheParentReflection()
        {
            var registry = new MirrorViewRegistry();
            MirrorView first = registry.GetView(null, Mirror(0, 10));

            MirrorView second = registry.GetView(first, Mirror(1, 20));

            // x -> 20 - x inside the first view, then 20 - x again in real coordinates: a shift by 20
            Assert.Equal(20f, Vector2.Transform(Vector2.Zero, second.Transform).X, 0.001f);
        }

        [Fact]
        public void Clear_ForgetsViewsAndRestartsIds()
        {
            var registry = new MirrorViewRegistry();
            MirrorView before = registry.GetView(null, Mirror(0, 10));

            registry.Clear();
            MirrorView after = registry.GetView(null, Mirror(0, 10));

            Assert.NotSame(before, after);
            Assert.Equal(before.Id, after.Id);
        }
    }
}
