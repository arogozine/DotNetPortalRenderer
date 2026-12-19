using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Map = {Map}")]
public sealed class Arguments
{
    public required string? IWad { get; init; }
    public required string? PWad { get; init; }
    public required string Map { get; init; }
    public required string? DukePath { get; init; }
}
