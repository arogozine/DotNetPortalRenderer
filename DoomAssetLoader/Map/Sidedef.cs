namespace DoomAssetLoader.Map;

/// <summary>
/// A Doom map sidedef.
/// </summary>
public sealed class Sidedef
{
    /// <summary>
    /// Texture X-offset.
    /// </summary>
    public readonly ushort XOffset;

    /// <summary>
    /// Texture Y-offset.
    /// </summary>
    public readonly ushort YOffset;

    /// <summary>
    /// Upper (above neighboring sector) texture.
    /// </summary>
    public readonly string UpperTexture;

    /// <summary>
    /// Lower (below neighboring sector) texture.
    /// </summary>
    public readonly string LowerTexture;

    /// <summary>
    /// Middle (over neighboring sector, or wall) texture.
    /// </summary>
    public readonly string MiddleTexture;

    /// <summary>
    /// Sector this sidedef faces.
    /// </summary>
    public readonly ushort Sector;

    public string? UpperTextureNullable => UpperTexture == "-" ? null : UpperTexture;

    public string? MiddleTextureNullable => MiddleTexture == "-" ? null : MiddleTexture;

    public string? LowerTextureNullable => LowerTexture == "-" ? null : LowerTexture;

    public Sidedef(ushort xOffset, ushort yOffset, string upperTexture, string lowerTexture, string middleTexture, ushort sector)
    {
        XOffset = xOffset;
        YOffset = yOffset;
        UpperTexture = upperTexture;
        LowerTexture = lowerTexture;
        MiddleTexture = middleTexture;
        Sector = sector;
    }
}
