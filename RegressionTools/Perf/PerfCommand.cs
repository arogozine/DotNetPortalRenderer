using SoftwareRendererModels;
using System.CommandLine;
using System.Globalization;

namespace RegressionTools;

// AI Assisted
internal static class PerfCommand
{
    // smaller differences are not told apart, however steady the rounds were
    private const double MinimumNoise = 0.03;

    public static Command Create()
    {
        var iwadOption = new Option<string?>("--iwad") { Description = "Doom IWAD file path" };
        var pwadOption = new Option<string?>("--pwad") { Description = "Doom PWAD file path" };
        var grpOption = new Option<string?>("--grp") { Description = "Duke GRP folder path" };
        var mapOption = new Option<string[]>("--map") { Description = "Map names", Required = true, AllowMultipleArgumentsPerToken = true };
        var baselineOption = new Option<string>("--baseline") { Description = "Baseline timings file path", Required = true };
        var roundsOption = new Option<int>("--rounds") { Description = "Timed rounds", DefaultValueFactory = static _ => 30 };
        var warmupOption = new Option<int>("--warmup") { Description = "Untimed rounds run first", DefaultValueFactory = static _ => 10 };

        RequireAtLeast(roundsOption, 1);
        RequireAtLeast(warmupOption, 0);

        var record = new Command("record", "Time fixed views of the maps and write the timings to the baseline file")
        {
            iwadOption, pwadOption, grpOption, mapOption, baselineOption, roundsOption, warmupOption
        };

        var compare = new Command("compare", "Time fixed views of the maps and compare with the baseline file")
        {
            iwadOption, pwadOption, grpOption, mapOption, baselineOption, roundsOption, warmupOption
        };

        record.SetAction(parseResult =>
        {
            // before measuring, so that a path that can't be written to doesn't cost a whole run
            string baselinePath = Path.GetFullPath(parseResult.GetRequiredValue(baselineOption));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(baselinePath)!);

            MapTimings[] timings = Measure(parseResult);
            File.WriteAllLines(baselinePath, timings.Select(Write));

            Console.WriteLine($"{"map",-8}{"views",7}{"frame us",12}{"noise",8}{"sprites us",13}{"noise",8}{"heavy us",11}");

            foreach (MapTimings map in timings)
            {
                Console.WriteLine(FormattableString.Invariant(
                    $"{map.Map,-8}{map.Views,7}{map.Frame,12:F1}{map.FrameNoise,8:P1}{map.Sprites,13:F1}{map.SpritesNoise,8:P1}{map.SpritesHeavy,11:F1}"));
            }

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

            Dictionary<string, MapTimings> baseline = File.ReadAllLines(baselinePath).Select(Read).ToDictionary(static map => map.Map);
            MapTimings[] timings = Measure(parseResult);

            Console.WriteLine("Change against the baseline, negative is faster. '~' is within the noise.");
            Console.WriteLine($"{"map",-8}{"frame us",22}{"change",10}{"sprites us",22}{"change",10}{"heavy us",18}{"change",9}");

            int result = 0;

            foreach (MapTimings now in timings)
            {
                if (!baseline.TryGetValue(now.Map, out MapTimings before) || before.Views != now.Views)
                {
                    Console.Error.WriteLine($"{now.Map}: not in the baseline with the same {now.Views} views");
                    result = 2;
                    continue;
                }

                string frame = Change(before.Frame, now.Frame, Math.Max(before.FrameNoise, now.FrameNoise));
                string sprites = Change(before.Sprites, now.Sprites, Math.Max(before.SpritesNoise, now.SpritesNoise));
                // one view in twenty rests on fewer timings than the means, so it has no noise estimate
                string heavy = FormattableString.Invariant($"{now.SpritesHeavy / before.SpritesHeavy - 1:+0.0%;-0.0%}");

                Console.WriteLine(FormattableString.Invariant(
                    $"{now.Map,-8}{Pair(before.Frame, now.Frame),22}{frame,10}{Pair(before.Sprites, now.Sprites),22}{sprites,10}{Pair(before.SpritesHeavy, now.SpritesHeavy),18}{heavy,9}"));
            }

            return result;
        });

        return new Command("perf", "Frame and sprite stage timings on real maps")
        {
            record, compare
        };

        MapTimings[] Measure(ParseResult parseResult)
        {
#if DEBUG
            Console.Error.WriteLine("Warning: this is a Debug build, its timings mean little. Run with -c Release.");
#endif
            Arguments[] maps = parseResult.GetRequiredValue(mapOption).Select(map => new Arguments
            {
                IWad = parseResult.GetValue(iwadOption),
                PWad = parseResult.GetValue(pwadOption),
                Map = map,
                DukePath = parseResult.GetValue(grpOption)
            }).ToArray();

            return PerfRun.Measure(maps, parseResult.GetValue(warmupOption), parseResult.GetValue(roundsOption));
        }
    }

    private static void RequireAtLeast(Option<int> option, int minimum) => option.Validators.Add(result =>
    {
        if (result.GetValueOrDefault<int>() < minimum)
        {
            result.AddError($"{option.Name} must be at least {minimum}");
        }
    });

    private static string Pair(double before, double now) => FormattableString.Invariant($"{before:F1} > {now:F1}");

    private static string Change(double before, double now, double noise)
    {
        double change = now / before - 1;
        string mark = Math.Abs(change) <= Math.Max(noise, MinimumNoise) ? "~" : string.Empty;

        return FormattableString.Invariant($"{mark}{change:+0.0%;-0.0%}");
    }

    private static string Write(MapTimings map) => string.Join('\t',
        map.Map,
        map.Views.ToString(CultureInfo.InvariantCulture),
        map.Frame.ToString("R", CultureInfo.InvariantCulture),
        map.FrameNoise.ToString("R", CultureInfo.InvariantCulture),
        map.Sprites.ToString("R", CultureInfo.InvariantCulture),
        map.SpritesNoise.ToString("R", CultureInfo.InvariantCulture),
        map.SpritesHeavy.ToString("R", CultureInfo.InvariantCulture));

    private static MapTimings Read(string line)
    {
        string[] fields = line.Split('\t');

        return new MapTimings(
            fields[0],
            int.Parse(fields[1], CultureInfo.InvariantCulture),
            double.Parse(fields[2], CultureInfo.InvariantCulture),
            double.Parse(fields[3], CultureInfo.InvariantCulture),
            double.Parse(fields[4], CultureInfo.InvariantCulture),
            double.Parse(fields[5], CultureInfo.InvariantCulture),
            double.Parse(fields[6], CultureInfo.InvariantCulture));
    }
}
