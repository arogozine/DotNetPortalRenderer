using SoftwareRendererModels;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using SoftwareRendererModels.GameState;
using RenderingEngine.Loading;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Simulation;

namespace RenderingEngine;

/// <summary>
/// AI Assisted: a loaded map and the player in it. All members are called from the same thread.
/// </summary>
public sealed class GameSession
{
    private readonly PlayerFrame _playerSnapshot = new();
    private readonly long _animationStartTimestamp = Stopwatch.GetTimestamp();

    public RenderableMap Map { get; }
    public PlayerState Player { get; }
    public GameResourceType ResourceType { get; }
    public AssetStore Assets { get; }

    // AI Assisted: the renderer is replaced on every resize, the decoded textures are kept
    internal TextureStore Textures { get; } = new();

    public GameSession(Arguments arguments)
    {
        FixedGameState loaded = GameLoader.LoadFixedGameState(arguments);

        ResourceType = loaded.ResourceType;
        Assets = loaded.Assets;
        Map = GameRenderStateLoader.GenerateRenderableMap(loaded);
        Player = GameRenderStateLoader.GeneratePlayerLocation(loaded);
    }

    public void Update(in PlayerInput input, float scale)
    {
        PlayerController.Apply(input, Player, Map, scale);
    }

    /// <summary>
    /// The player as the renderer sees it. The same instance is refilled by every call.
    /// </summary>
    internal PlayerFrame CaptureSnapshot()
    {
        (float x, float y, float z) = Player.Where;
        (float sin, float cos) = MathF.SinCos(Player.Angle);

        _playerSnapshot.Sin = sin;
        _playerSnapshot.Cos = cos;
        _playerSnapshot.X = x;
        _playerSnapshot.Y = y;
        _playerSnapshot.Z = z;
        _playerSnapshot.Velocity = Player.Velocity;
        _playerSnapshot.Angle = Player.Angle;
        _playerSnapshot.Sector = Player.Sector;
        _playerSnapshot.Yaw = Player.Yaw;
        _playerSnapshot.AnimationSeconds = (float)Stopwatch.GetElapsedTime(_animationStartTimestamp).TotalSeconds;

        return _playerSnapshot;
    }
}
