using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using RenderingEngine.Engine;
using RenderingEngine.MapLoader;
using Tooling;
using SoftwareRendererModels;
using System.Diagnostics;

namespace RenderingEngine;

public sealed class PortalEngine
{
    public FixedGameState LoadedGameState { get; }
    public RenderableMap RenderableState { get; }
    public PlayerLocation PlayerLocation { get; }
    public GameRenderingThread? Renderer { get; private set; }

    public PortalEngine(Arguments arguments)
    {
        LoadedGameState = GameLoader.LoadFixedGameState(arguments);
        RenderableState = GameRenderStateLoader.GenerateRenderableMap(LoadedGameState);
        PlayerLocation = GameRenderStateLoader.GeneratePlayerLocation(LoadedGameState);
    }

    private readonly HashSet<Keys> _pressedKeys = [];

    // AI Assisted: only touched by the thread that calls Update
    private readonly PortalPlayerSnapshot _playerSnapshot = new();

    private readonly long _animationStartTimestamp = Stopwatch.GetTimestamp(); // AI Assisted

    public void Update(float scale)
    {
        const float moveSpeed = 0.5f;
        const float rotSpeed = 0.08f;

        bool shiftHeld = _pressedKeys.Contains(Keys.LeftShift) || _pressedKeys.Contains(Keys.RightShift);
        float speedMultiplier = shiftHeld ? 2f : 1f;

        if (_pressedKeys.Contains(Keys.Up) || _pressedKeys.Contains(Keys.W))
        {
            MoveUpDown(moveSpeed * scale * speedMultiplier);
        }

        if (_pressedKeys.Contains(Keys.Down) || _pressedKeys.Contains(Keys.S))
        {
            MoveUpDown(-moveSpeed * scale * speedMultiplier);
        }

        if (_pressedKeys.Contains(Keys.Right) || _pressedKeys.Contains(Keys.D))
        {
            Rotate(-rotSpeed * scale * speedMultiplier);
        }

        if (_pressedKeys.Contains(Keys.Left) || _pressedKeys.Contains(Keys.A))
        {
            Rotate(rotSpeed * scale * speedMultiplier);
        }
    }

    public void OnKeyDown(KeyboardKeyEventArgs keyArg)
    {
        _ = _pressedKeys.Add(keyArg.Key);
    }

    public void OnKeyUp(KeyboardKeyEventArgs keyArg)
    {
        _ = _pressedKeys.Remove(keyArg.Key);
    }

    private void Rotate(float rotSpeed)
    {
        PlayerLocation.Angle += rotSpeed;
        PlayerLocation.Angle = MathFormulas.ClampAngle(PlayerLocation.Angle);

        PlayerMovement.MovePlayer(PlayerLocation, RenderableState, 0, 0);
    }

    private void MoveUpDown(float acceleration)
    {
        (float sin, float cos) = MathF.SinCos(PlayerLocation.Angle);
        float moveX = cos * 5.5f * acceleration;
        float moveY = sin * 5.5f * acceleration;

        PlayerMovement.MovePlayer(PlayerLocation, RenderableState, moveX, moveY);
    }

    internal PortalPlayerSnapshot PortalPlayerSnapshot()
    {
        (float x, float y, float z) = PlayerLocation.Where;
        (float sin, float cos) = MathF.SinCos(PlayerLocation.Angle);

        PortalPlayerSnapshot snapShot = _playerSnapshot;

        snapShot.Sin = sin;
        snapShot.Cos = cos;
        snapShot.X = x;
        snapShot.Y = y;
        snapShot.Z = z;
        snapShot.Velocity = PlayerLocation.Velocity;
        snapShot.Angle = PlayerLocation.Angle;
        snapShot.Sector = PlayerLocation.Sector;
        snapShot.Yaw = PlayerLocation.Yaw;
        snapShot.AnimationSeconds = (float)Stopwatch.GetElapsedTime(_animationStartTimestamp).TotalSeconds; // AI Assisted

        return snapShot;
    }

    // AI Assisted
    public void RequestNextFrame()
    {
        Renderer?.RequestNextFrame(PortalPlayerSnapshot());
    }

    // AI Assisted: a thread that did not stop is kept, so that a second one is never started next to it
    public void StopRenderingThread()
    {
        if (Renderer is null || !Renderer.StopTheGameLoop())
        {
            return;
        }

        Renderer.Dispose();
        Renderer = null;
    }

    [MemberNotNull(nameof(Renderer))]
    public void StartRenderingThread(int width, int height)
    {
        StopRenderingThread();

        if (Renderer is not null)
        {
            throw new InvalidOperationException("The previous render thread is still running.");
        }

        Renderer = new GameRenderingThread(LoadedGameState.ResourceType, RenderableState);
        Renderer.StartTheGameLoop(width, height, PortalPlayerSnapshot());
    }
}
