using SoftwareRendererModels;
using System.CommandLine;

namespace RegressionTools;

// AI Assisted
/// <summary>a command that writes hash lines of a map to a baseline file, or compares with it</summary>
internal static class HashCommand
{
    /// <param name="subject">what is hashed, for the help text</param>
    /// <param name="render">makes the lines for a map, and writes the frames to a directory when it is given one</param>
    public static Command Create(string name, string description, string subject, Func<Arguments, string?, string[]> render)
    {
        var iwadOption = new Option<string?>("--iwad") { Description = "Doom IWAD file path" };
        var pwadOption = new Option<string?>("--pwad") { Description = "Doom PWAD file path" };
        var grpOption = new Option<string?>("--grp") { Description = "Duke GRP folder path" };
        var mapOption = new Option<string>("--map") { Description = "Map name or identifier", Required = true };
        var baselineOption = new Option<string>("--baseline") { Description = "Baseline hash file path", Required = true };

        var dumpOption = new Option<string?>("--dump") { Description = "Directory to write every frame to as PNG" };

        var record = new Command("record", $"Render {subject} and write the frame hashes to the baseline file")
        {
            iwadOption, pwadOption, grpOption, mapOption, baselineOption, dumpOption
        };

        var compare = new Command("compare", $"Render {subject} and compare the frame hashes with the baseline file")
        {
            iwadOption, pwadOption, grpOption, mapOption, baselineOption, dumpOption
        };

        record.SetAction(parseResult =>
        {
            string baselinePath = Path.GetFullPath(parseResult.GetRequiredValue(baselineOption));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(baselinePath)!);
            string[] lines = render(ReadArguments(parseResult), parseResult.GetValue(dumpOption));
            File.WriteAllLines(baselinePath, lines);
            int errors = CountErrors(lines);
            Console.WriteLine($"Recorded {lines.Length} frame hashes{DescribeErrors(errors)}");
            return errors == 0 ? 0 : 1;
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
            string[] actual = render(ReadArguments(parseResult), parseResult.GetValue(dumpOption));

            int mismatches = Math.Abs(expected.Length - actual.Length);
            for (int i = 0; i < Math.Min(expected.Length, actual.Length); i++)
            {
                if (expected[i] == actual[i])
                    continue;

                mismatches++;
                Console.Error.WriteLine($"MISMATCH expected: {expected[i]}");
                Console.Error.WriteLine($"         actual:   {actual[i]}");
            }

            string result = mismatches == 0 ? $"OK: {actual.Length} frame hashes match" : $"FAILED: {mismatches} mismatches";
            // a view that fails to render fails the run, even when the baseline has the same failure
            int errors = CountErrors(actual);
            Console.WriteLine(result + DescribeErrors(errors));
            return mismatches == 0 && errors == 0 ? 0 : 1;
        });

        return new Command(name, description)
        {
            record, compare
        };

        static int CountErrors(string[] lines) => lines.Count(static line => line.Contains(" error=", StringComparison.Ordinal));

        static string DescribeErrors(int errors) => errors == 0 ? string.Empty : $" ({errors} frames failed to render)";

        Arguments ReadArguments(ParseResult parseResult) => new()
        {
            IWad = parseResult.GetValue(iwadOption),
            PWad = parseResult.GetValue(pwadOption),
            Map = parseResult.GetRequiredValue(mapOption),
            DukePath = parseResult.GetValue(grpOption)
        };
    }
}
