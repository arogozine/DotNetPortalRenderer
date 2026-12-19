using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Sector = {Sector}")]
public sealed class PlayerStartDefinition
{
    public required XyzTuple Where { get; init; }
    public required float ViewAngle { get; init; }
    public required int Sector { get; init; }
}
