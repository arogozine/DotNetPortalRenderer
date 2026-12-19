using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using RenderingEngine;
using SoftwareRendererModels;
using System.Diagnostics;

namespace SoftwareRenderer;

internal enum WindowRenderState : byte
{
    InitialLoad = 0,
    Normal = 1,
    BeingResized = 2,
    Minimized = 3
}
