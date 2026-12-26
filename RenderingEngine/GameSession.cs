using RenderingEngine.Snapshot;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Simulation;

namespace RenderingEngine;

// AI Assisted
/// <summary>
/// a loaded map, its current state and the player in it. All members are called from the same thread.
/// </summary>
public sealed class GameSession
{
    private readonly TimeProvider _time;
    private readonly long _animationStartTimestamp;

    public MapData Map { get; }
    public WorldState World { get; }
    public PlayerState Player { get; }
    public GameResourceType ResourceType { get; }

    /// <param name="time">the clock that drives the animations. Null for the system's.</param>
    public GameSession(LoadedGame game, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _animationStartTimestamp = _time.GetTimestamp();

        PlayerStartDefinition start = game.Map.Player;

        ResourceType = game.ResourceType;
        Map = game.Map;
        World = new WorldState(game.Map);
        Player = new PlayerState
        {
            Angle = start.ViewAngle,
            Sector = start.Sector,
            Where = start.Where
        };
    }

    public void Update(in PlayerInput input, float scale)
    {
        PlayerController.Apply(input, Player, Map, World, scale);
    }

    /// <summary>copies what the next frame shows</summary>
    internal void CaptureInto(FrameSnapshot snapshot)
    {
        snapshot.Eye = CaptureEye();
        snapshot.AnimationSeconds = (float)_time.GetElapsedTime(_animationStartTimestamp).TotalSeconds;
        snapshot.CopyStates(World.Sectors, World.Sprites);
    }

    private Eye CaptureEye()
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
