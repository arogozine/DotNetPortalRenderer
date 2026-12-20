using System.CommandLine;

namespace RegressionTools;

// AI Assisted
internal static class Program
{
    private static int Main(string[] args)
    {
        var rootCommand = new RootCommand("Regression tools for the software renderer")
        {
            FrameHashCommand.Create()
        };

        return rootCommand.Parse(args).Invoke();
    }
}
