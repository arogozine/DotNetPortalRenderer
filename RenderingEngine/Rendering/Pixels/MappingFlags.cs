namespace RenderingEngine.Rendering.Pixels;

/// <summary>
/// Something a mapping does or not, as a type: the JIT compiles each case on its own and drops what it does not need.
/// AI Assisted
/// </summary>
internal interface IFlag
{
    static abstract bool IsOn { get; }
}

/// <summary>AI Assisted</summary>
internal readonly struct Yes : IFlag
{
    public static bool IsOn => true;
}

/// <summary>AI Assisted</summary>
internal readonly struct No : IFlag
{
    public static bool IsOn => false;
}
