namespace SoftwareRendererModels.Assets;

// AI Assisted
/// <summary>
/// palettes by id and shade, filled while the assets load and read while rendering
/// </summary>
public sealed class PaletteTable
{
    private readonly Dictionary<int, Dictionary<int, BGRA[]>> _paletteToShade = [];

    public void AddPalette(int id, BGRA[] lookup)
    {
        AddPalette(0, id, lookup);
    }

    public void AddPalette(int id, int shade, BGRA[] lookup)
    {
        if (!_paletteToShade.TryGetValue(id, out Dictionary<int, BGRA[]>? shadeLookup))
        {
            shadeLookup = [];
            _paletteToShade[id] = shadeLookup;
        }

        shadeLookup[shade] = lookup;
    }

    public BGRA[] Apply(scoped ReadOnlySpan<byte> lookup, int paletteId, int shade)
    {
        if (!_paletteToShade.ContainsKey(paletteId))
        {
            paletteId = 0;
        }

        Dictionary<int, BGRA[]> shadeLookup = _paletteToShade[paletteId];

        if (!shadeLookup.ContainsKey(shade))
        {
            shade = 0;
        }

        ReadOnlySpan<BGRA> palette = shadeLookup[shade];

        BGRA[] texture = new BGRA[lookup.Length];

        for (int i = 0; i < lookup.Length; i++)
        {
            byte index = lookup[i];
            texture[i] = palette[index];
        }

        return texture;
    }
}
