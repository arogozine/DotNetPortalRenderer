namespace DoomAssetLoader.Texture;

/// <summary>
/// Column of pixels going downwards. Pixel data is referenced by offset into the owning patch's source bytes.
/// </summary>
public readonly struct Post
{
    /// <summary>
    /// Row to begin drawing this post at. 0 means whatever height the PatchHeader (TopOffset)
    /// </summary>
    public readonly byte TopDelta;
    public readonly byte Length;
    public readonly int DataOffset;

    public Post(byte topDelta, byte length, int dataOffset)
    {
        TopDelta = topDelta;
        Length = length;
        DataOffset = dataOffset;
    }
}
