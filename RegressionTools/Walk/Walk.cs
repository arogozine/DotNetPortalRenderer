using RenderingEngine;
using System.Globalization;
using System.Security.Cryptography;
using Loading;

namespace RegressionTools;

/// <summary>
/// Plays fixed input on a real map the way the window does, through <see cref="GameSession"/> and <see cref="RenderHost"/>.
/// Returns a line per tick with where the player is and a hash of the frame.
/// AI Assisted.
/// </summary>
internal static unsafe class Walk
{
    private const int Width = 640;
    private const int Height = 400;
    private const int Walks = 12;
    private const int TicksPerWalk = 240;

    private static readonly TimeSpan TickLength = TimeSpan.FromSeconds(1.0 / 60);

    public static string[] Render(Arguments arguments, string? dumpDirectory)
    {
        if (dumpDirectory is not null)
        {
            _ = Directory.CreateDirectory(dumpDirectory);
        }

        var time = new ManualTime();
        var session = new GameSession(GameLoader.Load(arguments), time);
        using var host = new RenderHost(session);

        // the spawn, and places spread over the map
        (float X, float Y, float Z, int Sector, string Label)[] places = Viewpoints.Of(session).ToArray();
        int stride = Math.Max(1, places.Length / Walks);

        var lines = new List<string>(Walks * TicksPerWalk);
        var sectors = new HashSet<int>();

        host.Start(Width, Height);

        for (int walk = 0; walk < Walks && walk * stride < places.Length; walk++)
        {
            (float x, float y, float z, int sector, string label) = places[walk * stride];

            // the frame in flight still belongs to the last place
            if (host.WaitForRenderedFrame() == nint.Zero)
            {
                lines.Add($"{label} error=NoFrame");
                break;
            }

            session.Player.Where = (x, y, z);
            session.Player.Sector = sector;
            session.Player.Angle = 0f;
            host.RequestNextFrame();

            PlayerInput[] inputs = WalkScript.Create(walk, TicksPerWalk);

            for (int tick = 0; tick < inputs.Length; tick++)
            {
                (float seenX, float seenY, float seenZ) = session.Player.Where;
                string seen = string.Create(CultureInfo.InvariantCulture,
                    $"{label} tick={tick} sector={session.Player.Sector} x={seenX:R} y={seenY:R} z={seenZ:R} angle={session.Player.Angle:R}");
                _ = sectors.Add(session.Player.Sector);

                // as in the window, the world moves on while the frame is drawn. The frame must not show it.
                session.Update(inputs[tick], 1f);
                time.Advance(TickLength);

                nint frame = host.WaitForRenderedFrame();

                if (frame == nint.Zero)
                {
                    lines.Add($"{seen} error=NoFrame");
                    return [.. lines];
                }

                var pixels = new Span<byte>((void*)frame, Width * Height * sizeof(uint));
                lines.Add($"{seen} sha={Convert.ToHexString(SHA256.HashData(pixels))}");

                if (dumpDirectory is not null)
                {
                    FramePng.Save((void*)frame, Width, Height, Path.Combine(dumpDirectory, $"{label}_{tick:D3}.png"));
                }

                // a pixel the renderer leaves undrawn must not show the previous frame
                pixels.Clear();
                host.RequestNextFrame();
            }
        }

        Console.WriteLine($"The walks went through {sectors.Count} of {session.Map.Sectors.Length} sectors");

        return [.. lines];
    }
}
