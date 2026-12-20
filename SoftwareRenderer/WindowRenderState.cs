namespace SoftwareRenderer;

internal enum WindowRenderState : byte
{
    InitialLoad = 0,
    Normal = 1,
    BeingResized = 2,
    Minimized = 3
}
