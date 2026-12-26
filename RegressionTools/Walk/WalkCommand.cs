using System.CommandLine;

namespace RegressionTools;

/// <summary>
/// the command that hashes a played session.
/// AI Assisted.
/// </summary>
internal static class WalkCommand
{
    public static Command Create() =>
        HashCommand.Create("walk", "Player movement and frame hand-off regression check", "scripted walks", Walk.Render);
}
