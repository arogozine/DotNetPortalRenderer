namespace DoomAssetLoader.Texture;

public sealed class PatchHeader
{
    public readonly ushort Width;
    public readonly ushort Height;
    public readonly short LeftOffset;
    public readonly short TopOffset;

    private readonly byte[] _pixelSource;
    private readonly List<Post> _posts;
    private readonly int[] _columnStarts;

    public PatchHeader(ushort width, ushort height, short leftOffset, short topOffset, byte[] pixelSource, List<Post> posts, int[] columnStarts)
    {
        Width = width;
        Height = height;
        LeftOffset = leftOffset;
        TopOffset = topOffset;
        _pixelSource = pixelSource;
        _posts = posts;
        _columnStarts = columnStarts;
    }

    public ReadOnlySpan<Post> GetColumn(int column)
    {
        int start = _columnStarts[column];
        int length = _columnStarts[column + 1] - start;

        return CollectionsMarshal.AsSpan(_posts).Slice(start, length);
    }

    public ReadOnlySpan<byte> GetPixels(in Post post)
    {
        return _pixelSource.AsSpan(post.DataOffset, post.Length);
    }
}
