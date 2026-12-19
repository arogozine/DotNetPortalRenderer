namespace DoomAssetLoader.Udmf;

public abstract class UdmfObject
{
    public const string COMMENT = "comment";

    protected readonly Dictionary<string, string> Properties = [];

    [DisallowNull]
    public string? this[string key] {
        get {
            _ = Properties.TryGetValue(key, out string? value);
            return value;
        }
        set => Properties[key] = value;
    }

    public void Add(string key, string value)
    {
        Properties.Add(key, value);
    }

    public T? GetValue<T>(string key)
        where T : struct, IParsable<T>
    {
        if (Properties.TryGetValue(key, out string? strValue))
        {
            return T.Parse(strValue, null);
        }

        return default;
    }

    public T GetRequiredValue<T>(string key)
        where T : struct, IParsable<T>
    {
        return T.Parse(Properties[key], null);
    }
}
