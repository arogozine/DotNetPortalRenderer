using System.CommandLine;

namespace RegressionTools;

// AI Assisted
internal static class FrameHashCommand
{
    public static Command Create() =>
        HashCommand.Create("frame-hash", "Frame hash regression check", "fixed views", FrameHash.Render);
}
