using SoftwareRendererModels;
using System.CommandLine;

namespace RegressionTools;

// AI Assisted
internal static class FrameHashCommand
{
    public static Command Create()
    {
        var iwadOption = new Option<string?>("--iwad") { Description = "Doom IWAD file path" };
        var pwadOption = new Option<string?>("--pwad") { Description = "Doom PWAD file path" };
        var grpOption = new Option<string?>("--grp") { Description = "Duke GRP folder path" };
        var mapOption = new Option<string>("--map") { Description = "Map name or identifier", Required = true };
        var baselineOption = new Option<string>("--baseline") { Description = "Baseline hash file path", Required = true };

        var record = new Command("record", "Render fixed views and write the frame hashes to the baseline file")
        {
            iwadOption, pwadOption, grpOption, mapOption, baselineOption
        };

        var compare = new Command("compare", "Render fixed views and compare the frame hashes with the baseline file")
        {
            iwadOption, pwadOption, grpOption, mapOption, baselineOption
        };

        record.SetAction(parseResult =>
        {
            string[] lines = FrameHash.Render(ReadArguments(parseResult));
            File.WriteAllLines(parseResult.GetRequiredValue(baselineOption), lines);
            Console.WriteLine($"Recorded {lines.Length} frame hashes");
            return 0;
        });

        compare.SetAction(parseResult =>
        {
            string baselinePath = parseResult.GetRequiredValue(baselineOption);
            if (!File.Exists(baselinePath))
            {
                Console.Error.WriteLine($"Baseline '{baselinePath}' doesn't exist. Run 'record' first.");
                return 2;
            }

            string[] expected = File.ReadAllLines(baselinePath);
            string[] actual = FrameHash.Render(ReadArguments(parseResult));

            int mismatches = Math.Abs(expected.Length - actual.Length);
            for (int i = 0; i < Math.Min(expected.Length, actual.Length); i++)
            {
                if (expected[i] == actual[i])
                    continue;

                mismatches++;
                Console.Error.WriteLine($"MISMATCH expected: {expected[i]}");
                Console.Error.WriteLine($"         actual:   {actual[i]}");
            }

            Console.WriteLine(mismatches == 0 ? $"OK: {actual.Length} frame hashes match" : $"FAILED: {mismatches} mismatches");
            return mismatches == 0 ? 0 : 1;
        });

        return new Command("frame-hash", "Frame hash regression check")
        {
            record, compare
        };

        Arguments ReadArguments(ParseResult parseResult) => new()
        {
            IWad = parseResult.GetValue(iwadOption),
            PWad = parseResult.GetValue(pwadOption),
            Map = parseResult.GetRequiredValue(mapOption),
            DukePath = parseResult.GetValue(grpOption)
        };
    }
}
