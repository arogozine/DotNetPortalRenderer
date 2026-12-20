using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace RenderingEngine.Rendering.Mirrors;

// AI Assisted
/// <summary>
/// the mirrored views created so far. Looking through the same mirror from the same view always gives the same view.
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
    public MirrorView GetView(MirrorView? parent, LineDefinition mirrorLine)
    {
        return GetView(parent, mirrorLine.Id, mirrorLine.PointA, mirrorLine.PointB);
    }

    public MirrorView GetView(MirrorView? parent, int mirrorLineId, LineVector pointA, LineVector pointB)
    {
        var key = (parent?.Id ?? 0, mirrorLineId);

        if (_views.TryGetValue(key, out MirrorView? view))
        {
            return view;
        }

        view = new MirrorView(_nextViewId++, parent,
            MirrorView.CreateReflection(pointA, pointB, parent?.Transform ?? Matrix3x2.Identity));

        _views.Add(key, view);

        return view;
    }

    public void Clear()
    {
        _views.Clear();
        _nextViewId = 1;
    }
}
