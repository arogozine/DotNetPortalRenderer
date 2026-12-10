using SoftwareRendererModels;
using System.Numerics;

namespace RenderingEngine.Engine
{
    /// <summary>
    /// AI Assisted: the mirrored views created so far. Looking through the same mirror from the same view always gives the same view.
    /// </summary>
    internal sealed class MirrorViewRegistry
    {
        private readonly Dictionary<(int ParentViewId, int LineId), MirrorView> _views = [];
        private int _nextViewId = 1;

        /// <summary>
        /// Gets the view seen by looking through <paramref name="mirrorLine"/>
        /// </summary>
        /// <param name="parent">The view the mirror is seen from. Null for the real map.</param>
        /// <param name="mirrorLine">The mirror, in the coordinates of <paramref name="parent"/></param>
        public MirrorView GetView(MirrorView? parent, Line mirrorLine)
        {
            var key = (parent?.Id ?? 0, mirrorLine.Id);

            if (_views.TryGetValue(key, out MirrorView? view))
            {
                return view;
            }

            view = new MirrorView(_nextViewId++, parent,
                MirrorView.CreateReflection(mirrorLine.PointA, mirrorLine.PointB, parent?.Transform ?? Matrix3x2.Identity));

            _views.Add(key, view);

            return view;
        }

        public void Clear()
        {
            _views.Clear();
            _nextViewId = 1;
        }
    }
}
