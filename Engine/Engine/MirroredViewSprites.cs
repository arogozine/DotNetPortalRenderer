namespace RenderingEngine.Engine
{
    /// <summary>
    /// AI Assisted: which mirrored views had sectors entered this frame, and which real sectors those were.
    /// Sprites standing in those sectors are drawn again, mirrored, for each view.
    /// </summary>
    internal sealed class MirroredViewSprites
    {
        private readonly List<MirrorView> _views = [];
        private readonly List<HashSet<int>> _sectorIds = [];
        private readonly List<HashSet<int>> _sectorIdPool = [];
        private readonly Dictionary<int, int> _indexOfView = [];

        /// <summary>
        /// Views that had sectors entered this frame
        /// </summary>
        public IReadOnlyList<MirrorView> Views => _views;

        /// <summary>
        /// Ids of the real sectors that were entered in <see cref="Views"/>[index]
        /// </summary>
        public IReadOnlyList<HashSet<int>> SectorIds => _sectorIds;

        public void BeginFrame()
        {
            _views.Clear();
            _indexOfView.Clear();
            _sectorIds.Clear();
        }

        public void Record(MirrorView view, int realSectorId)
        {
            if (!_indexOfView.TryGetValue(view.Id, out int index))
            {
                index = _views.Count;
                _indexOfView.Add(view.Id, index);
                _views.Add(view);

                if (_sectorIdPool.Count <= index)
                {
                    _sectorIdPool.Add([]);
                }

                _sectorIdPool[index].Clear();
                _sectorIds.Add(_sectorIdPool[index]);
            }

            _ = _sectorIds[index].Add(realSectorId);
        }
    }
}
