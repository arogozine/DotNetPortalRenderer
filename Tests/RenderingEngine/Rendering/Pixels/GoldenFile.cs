using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Tests.RenderingEngine.Rendering.Pixels;

/// <summary>
/// Stored pixel hashes. Run the tests with PIXEL_GOLDEN_RECORD=1 to write them again, after checking that the
/// changed views are the expected ones.
/// AI Assisted
/// </summary>
internal static class GoldenFile
{
    private const string Folder = "Goldens";

    public static string Hash(ReadOnlySpan<uint> pixels) => Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(pixels)))[..32];

    public static void Verify(string name, IReadOnlyList<string> actual, [CallerFilePath] string callerPath = "")
    {
        string fileName = $"{name}.txt";

        if (Environment.GetEnvironmentVariable("PIXEL_GOLDEN_RECORD") == "1")
        {
            string directory = Path.Combine(Path.GetDirectoryName(callerPath)!, Folder);
            _ = Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, fileName), string.Join('\n', actual) + '\n');
            return;
        }

        string path = Path.Combine(AppContext.BaseDirectory, "RenderingEngine", "Rendering", "Pixels", Folder, fileName);
        Assert.True(File.Exists(path), $"No stored output at {path}");

        string[] expected = File.ReadAllLines(path);
        string[] different = [.. actual.Except(expected)];

        Assert.True(different.Length == 0 && expected.Length == actual.Count,
            $"{different.Length} of {actual.Count} cases differ from {fileName} ({expected.Length} stored):{Environment.NewLine}" +
            string.Join(Environment.NewLine, different.Take(20)));
    }
}
