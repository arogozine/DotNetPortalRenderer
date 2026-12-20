namespace BuildAssetLoader.Con;

// AI Assisted
// Flat commands from Commands.Preprocessor.cs and the `define` entry in Commands.cs.
public static partial class ConTreeBuilder
{
    private static Command? TryParsePreprocessor(CommandList command, ConTreeCursor cursor) => command switch
    {
        CommandList.Include => new IncludeCommand(cursor.ReadValue()),
        CommandList.IncludeDefault => new IncludeDefaultCommand(),
        CommandList.Define => new DefineCommand(cursor.ReadValue(), cursor.ReadValue()),

        _ => null,
    };
}
