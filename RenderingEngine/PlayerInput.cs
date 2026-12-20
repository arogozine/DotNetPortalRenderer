namespace RenderingEngine;

// AI Assisted
// what the player is asking for during one tick, independent of the input device
public readonly struct PlayerInput
{
    public bool Forward { get; init; }
    public bool Backward { get; init; }
    public bool TurnLeft { get; init; }
    public bool TurnRight { get; init; }
    public bool Run { get; init; }
}
