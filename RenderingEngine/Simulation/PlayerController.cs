using SoftwareRendererModels.Map;
using RenderingEngine.Geometry;

namespace RenderingEngine.Simulation;

// AI Assisted
internal static class PlayerController
{
    private const float MoveSpeed = 0.5f;
    private const float TurnSpeed = 0.08f;
    private const float MoveScale = 5.5f;
    private const float RunMultiplier = 2f;

    /// <summary>
    /// Applies one tick of input. <paramref name="scale"/> is the length of the tick in 1/60 of a second.
    /// </summary>
    public static void Apply(in PlayerInput input, PlayerState player, MapData map, WorldState world, float scale)
    {
        float step = scale * (input.Run ? RunMultiplier : 1f);

        if (input.Forward)
        {
            Move(player, map, world, MoveSpeed * step);
        }

        if (input.Backward)
        {
            Move(player, map, world, -MoveSpeed * step);
        }

        if (input.TurnRight)
        {
            Turn(player, map, world, -TurnSpeed * step);
        }

        if (input.TurnLeft)
        {
            Turn(player, map, world, TurnSpeed * step);
        }
    }

    private static void Turn(PlayerState player, MapData map, WorldState world, float angle)
    {
        player.Angle = MathFormulas.ClampAngle(player.Angle + angle);

        PlayerMovement.MovePlayer(player, map, world, 0, 0);
    }

    private static void Move(PlayerState player, MapData map, WorldState world, float acceleration)
    {
        (float sin, float cos) = MathF.SinCos(player.Angle);

        PlayerMovement.MovePlayer(player, map, world, cos * MoveScale * acceleration, sin * MoveScale * acceleration);
    }
}
