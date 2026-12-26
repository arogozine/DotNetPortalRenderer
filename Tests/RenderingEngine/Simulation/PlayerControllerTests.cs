using static Tests.RenderingEngine.Rendering.TestMaps;
using RenderingEngine;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using SoftwareRendererModels.GameState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Simulation;
using Tests.RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Simulation;

// AI Assisted
public class PlayerControllerTests
{
    private static RenderableMap CreateSquareRoom() =>
        new(Map(Polygon(0, new(0, 0), new(0, 1000), new(1000, 1000), new(1000, 0))), []);

    private static PlayerState Apply(PlayerInput input, float x = 500f)
    {
        var player = new PlayerState { Where = (x, 500f, 41f), Angle = 0f, Sector = 0 };

        PlayerController.Apply(input, player, CreateSquareRoom(), 1f);

        return player;
    }

    [Theory]
    [InlineData(true, false, false, 502.75f)]
    [InlineData(false, true, false, 497.25f)]
    [InlineData(true, false, true, 505.5f)]
    [InlineData(false, false, false, 500f)]
    public void Apply_Movement_MovesAlongTheViewAngle(bool forward, bool backward, bool run, float expectedX)
    {
        PlayerState player = Apply(new PlayerInput { Forward = forward, Backward = backward, Run = run });

        Assert.Equal(expectedX, player.Where.X, 0.001f);
        Assert.Equal(500f, player.Where.Y, 0.001f);
    }

    [Fact]
    public void Apply_TurnLeftAndRight_TurnsInOppositeDirections()
    {
        float left = Apply(new PlayerInput { TurnLeft = true }).Angle;
        float right = Apply(new PlayerInput { TurnRight = true }).Angle;

        Assert.Equal(MathFormulas.ClampAngle(0.08f), left, 0.001f);
        Assert.Equal(MathFormulas.ClampAngle(-0.08f), right, 0.001f);
    }

    [Fact]
    public void Apply_MovingIntoAWall_StaysPut()
    {
        PlayerState player = Apply(new PlayerInput { Forward = true }, x: 999f);

        Assert.Equal(999f, player.Where.X);
    }
}
