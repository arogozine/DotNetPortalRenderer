using SoftwareRendererModels;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using RenderingEngine;
using Tooling;

namespace SoftwareRenderer;

// AI Assisted
public partial class SoftwareRendererWindow : GameWindow
{
    private const int DefaultWidth = 1280;
    private const int DefaultHeight = 720;

    private readonly GameSession _session;
    private readonly RenderHost _renderHost;

    private int _lastWidth = -1;
    private int _lastHeight = -1;
    private WindowRenderState _renderState;

    public SoftwareRendererWindow(Arguments arguments, GameWindowSettings gameWindowSettings, NativeWindowSettings nativeWindowSettings)
        : base(gameWindowSettings, nativeWindowSettings)
    {
        _session = new GameSession(arguments);
        _renderHost = new RenderHost(_session);
    }

    public static SoftwareRendererWindow CreateNew(Arguments arguments)
    {
        return new SoftwareRendererWindow(
            arguments,
            new GameWindowSettings
            {
                UpdateFrequency = 60,
                Win32SuspendTimerOnDrag = false
            },
            new NativeWindowSettings
            {
                Title = "Software Renderer",
                ClientSize = (DefaultWidth, DefaultHeight),
                Profile = ContextProfile.Core,
                Flags = ContextFlags.ForwardCompatible,
                API = ContextAPI.OpenGL,
                APIVersion = new(4, 1)
            }
        );
    }

    protected override void OnLoad()
    {
        base.OnLoad();

        GL.LoadBindings(new GLFWBindingsContext());
        EnableDebugOutput();

        BuildShader();
        BuildQuad();

        _renderState = WindowRenderState.InitialLoad;

        StartTheGameLoop();
    }

    protected override void OnFramebufferResize(FramebufferResizeEventArgs e)
    {
        // Minimized State
        if (e.Width == 0 || e.Height == 0)
        {
            base.OnFramebufferResize(e);
            _renderState = WindowRenderState.Minimized;
            return;
        }

        // Coming back from minimized state
        if (_renderState == WindowRenderState.Minimized)
        {
            base.OnFramebufferResize(e);
            _renderState = WindowRenderState.Normal;

            // No need to re-create if same width & height
            if (_lastHeight == e.Height && _lastWidth == e.Width)
            {
                return;
            }
        }

        GL.Viewport(0, 0, e.Width, e.Height);

        _renderState = WindowRenderState.BeingResized;

        base.OnFramebufferResize(e);
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        float scale = (float)(args.Time * 60.0);
        _session.Update(ReadPlayerInput(), scale);

        // TEMP sprite dump
        // if (KeyboardState.IsKeyPressed(Keys.F9))
        // {
            // RenderHost.RequestSpriteDump();
        // }

        base.OnUpdateFrame(args);
    }

    protected override void OnRenderFrame(FrameEventArgs e)
    {
        base.OnRenderFrame(e);

        // 1. Don't render if minimized
        // 2. On initial load, build texture, then start normal rendering
        // 3. On normal behavior, copy pointer via TexSubImage2D
        // 4. On resize, render one frame with old resolution, then re-build texture after buffer swap

        if (_renderState == WindowRenderState.Minimized)
        {
            return;
        }

        // Initial Load - Build Texture
        if (_renderState == WindowRenderState.InitialLoad)
        {
            BuildTexture();
            _renderState = WindowRenderState.Normal;
            return;
        }

        nint bgraPtr = _renderHost.WaitForRenderedFrame();

        if (bgraPtr == nint.Zero)
        {
            AsyncLogger.Default.AddLog(LogSeverity.Error, "No frame from the render thread, closing");
            Close();
            return;
        }

        BindTexture(bgraPtr);
        SwapBuffers();

        if (_renderState == WindowRenderState.BeingResized)
        {
            StopTheGameLoop();
            StartTheGameLoop();

            BuildTexture();
            _renderState = WindowRenderState.Normal;
            return;
        }

        _renderHost.RequestNextFrame();
    }

    private PlayerInput ReadPlayerInput()
    {
        KeyboardState keys = KeyboardState;

        return new PlayerInput
        {
            Forward = keys.IsKeyDown(Keys.Up) || keys.IsKeyDown(Keys.W),
            Backward = keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S),
            TurnLeft = keys.IsKeyDown(Keys.Left) || keys.IsKeyDown(Keys.A),
            TurnRight = keys.IsKeyDown(Keys.Right) || keys.IsKeyDown(Keys.D),
            Run = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift)
        };
    }

    private void StartTheGameLoop()
    {
        _renderHost.Start(FramebufferSize.X, FramebufferSize.Y);
    }

    private void StopTheGameLoop()
    {
        _renderHost.Stop();
    }

    protected override void OnUnload()
    {
        StopTheGameLoop();

        GL.DeleteVertexArray(_vao);
        GL.DeleteBuffer(_vbo);
        GL.DeleteTexture(_texture);
        GL.DeleteProgram(_shader);

        base.OnUnload();
    }
}
