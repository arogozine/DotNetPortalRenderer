using BuildAssetLoader;
using Tooling;
using System.CommandLine;
using System.Diagnostics;
using Loading;

namespace SoftwareRenderer;

internal partial class Program
{
    static int Main(string[] args)
    {
        AsyncLogger.Default.AddLog(LogSeverity.Info, "Software Renderer Started");

        var iwadOption = new Option<string?>("--iwad")
        {
            Description = "Doom IWAD file path"
        };

        var pwadOption = new Option<string?>("--pwad")
        {
            Description = "Doom PWAD file path"
        };

        var mapOption = new Option<string>("--map")
        {
            Description = "Map name or identifier. With --grp, also a path to a .MAP file",
            Required = true
        };

        var dukeGrpOption = new Option<string?>("--grp")
        {
            Description = "Duke GRP folder path"
        };

        var noPinningOption = new Option<bool>("--no-pinning")
        {
            Description = "Let the system choose the cores of the render threads"
        };

        mapOption.Validators.Add((result) =>
        {
            string? map = result.GetValue(mapOption);

            string? error = null;

            if (map is not null && BuildFileParser.IsMapFileName(map))
            {
                if (string.IsNullOrEmpty(result.GetValue(dukeGrpOption)))
                    error = "A .MAP file can only be loaded together with --grp.";
                else if (!File.Exists(map))
                    error = $"File '{map}' doesn't exist";
            }
            else if (!IsValidMapName(map))
            {
                error = "Invalid map value. Must be a .MAP file path, or 1..32 characters containing only letters, digits, '_' or '-'.";
            }

            if (error is not null)
            {
                AsyncLogger.Default.AddLog(LogSeverity.Warning, error);

                result.AddError($"Error: {error}");
            }
        });

        iwadOption.Validators.Add((result) =>
        {
            string? iwad = result.GetValue(iwadOption);

            if (string.IsNullOrEmpty(iwad))
            {
                const string error = "Missing required argument: --iwad";

                AsyncLogger.Default.AddLog(LogSeverity.Warning, error);

                result.AddError($"Error: {error}");
            }
        });

        AddFileValidationCheck(iwadOption);
        AddFileValidationCheck(pwadOption);
        AddPathValidationCheck(dukeGrpOption);

        AddDoomOrDukeExclusive(iwadOption);
        AddDoomOrDukeExclusive(pwadOption);
        AddDoomOrDukeExclusive(dukeGrpOption);

        var rootCommand = new RootCommand("Software Renderer")
        {
            iwadOption,
            pwadOption,
            mapOption,
            dukeGrpOption,
            noPinningOption
        };

        rootCommand.SetAction(parseResult =>
        {
            var iwad = parseResult.GetValue(iwadOption);
            var pwad = parseResult.GetValue(pwadOption);
            var map = parseResult.GetValue(mapOption);
            var grp = parseResult.GetValue(dukeGrpOption);

            HandleCommand(iwad, pwad, map!, grp, pinThreads: !parseResult.GetValue(noPinningOption));
        });

        return rootCommand.Parse(args).Invoke();

        void AddDoomOrDukeExclusive(Option<string?> option)
        {
            option.Validators.Add((result) =>
            {
                string? grp = result.GetValue(dukeGrpOption);
                string? iwad = result.GetValue(iwadOption);
                string? pwad = result.GetValue(pwadOption);

                bool usingPaletteGrp = !string.IsNullOrEmpty(grp);
                bool usingWads = !string.IsNullOrEmpty(iwad) || !string.IsNullOrEmpty(pwad);

                if (usingPaletteGrp && usingWads)
                {
                    const string error = "Cannot mix iwad/pwad with palette/grp. Choose one set of arguments.";
                    AsyncLogger.Default.AddLog(LogSeverity.Warning, error);
                    result.AddError(error);
                }
            });
        }

        static void AddFileValidationCheck(Option<string?> option)
        {
            option.Validators.Add((result) =>
            {
                string? path = result.GetValue(option);

                if (path != null && !File.Exists(path))
                {
                    string error = $"File '{path}' doesn't exist";
                    AsyncLogger.Default.AddLog(LogSeverity.Warning, error);
                    result.AddError(error);
                }
            });
        }

        static void AddPathValidationCheck(Option<string?> option)
        {
            option.Validators.Add((result) =>
            {
                string? path = result.GetValue(option);

                if (path != null && !Path.Exists(path))
                {
                    string error = $"File '{path}' doesn't exist";
                    AsyncLogger.Default.AddLog(LogSeverity.Warning, error);
                    result.AddError(error);
                }
            });
        }

        static bool IsValidMapName(string? map)
        {
            if (string.IsNullOrEmpty(map) || map.Length > 32)
                return false;

            return map.All(static (c) => char.IsLetterOrDigit(c) || c == '_' || c == '-');
        }
    }

    private static void HandleCommand(string? iwad, string? pwad, string map, string? dukePath, bool pinThreads)
    {
        var parsedArgs = new Arguments
        {
            IWad = iwad,
            PWad = pwad,
            Map = map,
            DukePath = dukePath
        };

        AsyncLogger.Default.AddLog(LogSeverity.Info, $"IWAD: {iwad}, PWAD: {pwad}, Duke Path: {dukePath}, Map: {map}");

        try
        {
            using var skiaWindow = SoftwareRendererWindow.CreateNew(parsedArgs, pinThreads);
            // Collect after parsing map, we don't need those objects anymore
            GC.Collect();

            AsyncLogger.Default.AddLog(LogSeverity.Info, "Skia Render Window Loaded");
            skiaWindow.Run();
        }
        catch (Exception ex)
        {
            Debugger.Break();

            AsyncLogger.Default.AddLog(LogSeverity.Error, "Critical Application Failure", ex);

        }

        AsyncLogger.Default.AddLog(LogSeverity.Info, "Application Exited");
        AsyncLogger.Default.Dispose();
    }
}
