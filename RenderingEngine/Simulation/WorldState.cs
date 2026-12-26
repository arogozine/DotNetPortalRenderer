using SoftwareRendererModels.Map;

namespace RenderingEngine.Simulation;

/// <summary>
/// the current values of the sectors and sprites of a map. Starts with the initial ones of the map, which stay as they are.
/// The renderer never reads it, only the copies made for each frame.
/// AI Assisted
/// </summary>
[DebuggerDisplay("Sectors = {_sectors.Length}, Sprites = {_spriteCount}")]
public sealed class WorldState
{
    private readonly SectorState[] _sectors;

    private SpriteState[] _sprites;
    private int _spriteCount;

    // the slots of removed sprites
    private readonly Stack<int> _freeSlots = new();
    private readonly HashSet<int> _removed = [];

    public WorldState(MapData map)
    {
        _sectors = [.. map.InitialSectors];
        _sprites = [.. map.InitialSprites];
        _spriteCount = _sprites.Length;
    }

    /// <param name="stateId">the <see cref="MapSector.StateId"/> of the sector</param>
    public ref readonly SectorState Sector(int stateId) => ref _sectors[stateId];

    /// <summary>by <see cref="MapSector.StateId"/></summary>
    public ReadOnlySpan<SectorState> Sectors => _sectors;

    /// <summary>The index of a sprite stays the same until it is removed. Removed sprites are still here, and not visible.</summary>
    public ReadOnlySpan<SpriteState> Sprites => _sprites.AsSpan(0, _spriteCount);

    public void SetSector(int stateId, in SectorState state) => _sectors[stateId] = state;

    public void SetSprite(int index, in SpriteState state)
    {
        Debug.Assert(!_removed.Contains(index), "The sprite was removed.");

        _sprites.AsSpan(0, _spriteCount)[index] = state;
    }

    /// <summary>
    /// adds a sprite, in the slot of a removed one if there is any. Sprites that look the same should share their <see cref="MapSprite"/>.
    /// </summary>
    /// <returns>the index of the sprite</returns>
    public int Spawn(in SpriteState state)
    {
        if (_freeSlots.TryPop(out int index))
        {
            _ = _removed.Remove(index);
        }
        else
        {
            index = _spriteCount;

            if (index == _sprites.Length)
            {
                Array.Resize(ref _sprites, Math.Max(16, index * 2));
            }

            _spriteCount++;
        }

        _sprites[index] = state;

        return index;
    }

    /// <summary>
    /// hides the sprite and gives its slot to a later <see cref="Spawn"/>. Does nothing when it was already removed.
    /// </summary>
    public void Remove(int index)
    {
        ref SpriteState sprite = ref _sprites.AsSpan(0, _spriteCount)[index];

        if (_removed.Add(index))
        {
            sprite = sprite with { Visible = false };
            _freeSlots.Push(index);
        }
    }
}
