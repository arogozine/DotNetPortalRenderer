using RenderingEngine;

namespace RegressionTools;

/// <summary>
/// the fixed input of a walk: runs and turns of varying length, which change direction often enough to get away from walls.
/// AI Assisted.
/// </summary>
internal static class WalkScript
{
    /// <summary>the same input for the same <paramref name="walk"/> and <paramref name="ticks"/>, on every run</summary>
    public static PlayerInput[] Create(int walk, int ticks)
    {
        var inputs = new PlayerInput[ticks];
        uint state = (uint)walk + 1;
        int tick = 0;

        while (tick < ticks)
        {
            bool left = Next(2) == 0;
            bool run = Next(3) != 0;
            bool backward = Next(8) == 0;

            Add(8 + Next(24), new PlayerInput { Forward = !backward, Backward = backward, Run = run });
            Add(2 + Next(10), new PlayerInput { Forward = Next(2) == 0, TurnLeft = left, TurnRight = !left, Run = run });
        }

        return inputs;

        void Add(int count, PlayerInput input)
        {
            for (int i = 0; i < count && tick < ticks; i++)
            {
                inputs[tick++] = input;
            }
        }

        // not System.Random, whose sequence could change with the runtime
        int Next(int limit)
        {
            state = (state * 1664525) + 1013904223;
            return (int)((state >> 16) % (uint)limit);
        }
    }
}
