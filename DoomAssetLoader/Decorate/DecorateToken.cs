namespace DoomAssetLoader.Decorate;

// AI Assisted
public sealed record DecorateToken(DecorateTokenType Type, string Text)
{
    public static readonly DecorateToken EndOfLine = new(DecorateTokenType.EndOfLine, "\n");
    public static readonly DecorateToken EndOfFile = new(DecorateTokenType.EndOfFile, string.Empty);
}
