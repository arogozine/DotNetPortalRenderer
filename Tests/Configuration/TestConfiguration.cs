// AI Assisted
using System.Text.Json;

namespace Tests;

public sealed class TestConfiguration
{
    public string DukeNukemDirectory { get; init; } = "";

    public string DoomDirectory { get; init; } = "";

    public static TestConfiguration Current { get; } = Load();

    private static TestConfiguration Load()
    {
        TestConfiguration baseSettings = Read("testsettings.json");
        TestConfiguration localSettings = Read("testsettings.local.json");

        return new TestConfiguration
        {
            DukeNukemDirectory = string.IsNullOrWhiteSpace(localSettings.DukeNukemDirectory)
                ? baseSettings.DukeNukemDirectory
                : localSettings.DukeNukemDirectory,
            DoomDirectory = string.IsNullOrWhiteSpace(localSettings.DoomDirectory)
                ? baseSettings.DoomDirectory
                : localSettings.DoomDirectory
        };
    }

    private static TestConfiguration Read(string fileName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, fileName);

        if (!File.Exists(path))
        {
            return new TestConfiguration();
        }

        using FileStream stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<TestConfiguration>(stream) ?? new TestConfiguration();
    }
}
