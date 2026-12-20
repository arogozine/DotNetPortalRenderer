namespace SoftwareRendererModels.FixedState;

// AI Assisted
/// <summary>
/// the textures and palettes of one loaded game. Filled while loading, read while rendering.
/// </summary>
public sealed class AssetStore
{
    private const string FallBack = "-";
    private readonly Dictionary<string, GameTexture> _textures = [];

    public AssetStore()
    {
        var data = new BGRA[128 * 128];
        data.AsSpan().Fill(BGRA.Green);

        _textures[FallBack] = new DoomTexture(FallBack, 128, 128, data);
    }

    public PaletteTable Palettes { get; } = new();

    public IEnumerable<string> TextureNames => _textures.Keys;

    public void Add(string name, GameTexture texture)
    {
        _textures[name.ToUpperInvariant()] = texture;
    }

    public bool HasTexture(string? name)
    {
        return name is not null && _textures.ContainsKey(name.ToUpperInvariant());
    }

    public GameTexture GetTexture(GameTextureInfo? textureInfo) => GetTexture(textureInfo?.Name);

    public GameTexture GetTexture(string? name)
    {
        if (name is null)
        {
            return _textures[FallBack];
        }

        return _textures.TryGetValue(name.ToUpperInvariant(), out GameTexture? texture) ? texture : _textures[FallBack];
    }
}
