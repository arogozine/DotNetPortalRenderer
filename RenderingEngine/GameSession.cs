using RenderingEngine.Snapshot;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Simulation;

namespace RenderingEngine;

// AI Assisted
/// <summary>
/// a loaded map and the player in it. All members are called from the same thread.
/// </summary>
public sealed class GameSession
{
    private readonly TimeProvider _time;
    private readonly long _animationStartTimestamp;

    public RenderableMap Map { get; }
    public PlayerState Player { get; }
    public GameResourceType ResourceType { get; }

    /// <param name="time">the clock that drives the animations. Null for the system's.</param>
    public GameSession(LoadedGame game, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _animationStartTimestamp = _time.GetTimestamp();

        PlayerStartDefinition start = game.Map.Player;

        ResourceType = game.ResourceType;
        Map = RenderableMap.Create(game.Map);
        Player = new PlayerState
        {
            Angle = start.ViewAngle,
            Sector = start.Sector,
            Where = start.Where
        };
    }

    public void Update(in PlayerInput input, float scale)
    {
        PlayerController.Apply(input, Player, Map, scale);
    }

    /// <summary>how long the animations have been running</summary>
    internal float AnimationSeconds => (float)_time.GetElapsedTime(_animationStartTimestamp).TotalSeconds;

    /// <summary>the player as the renderer sees it</summary>
    internal Eye CaptureEye()
    {
        (float x, float y, float z) = Player.Where;
        (float sin, float cos) = MathF.SinCos(Player.Angle);

        return new Eye
        {
            Sector = Player.Sector,
            Angle = Player.Angle,
            Sin = sin,
            Cos = cos,
            X = x,
            Y = y,
            Z = z,
            Yaw = Player.Yaw
        };
    }
}
