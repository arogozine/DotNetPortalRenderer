using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering;

/// <summary>
/// a drawn portal wall that leads on to the next depth, and the entry it was drawn for.
/// AI Assisted
/// </summary>
internal readonly record struct LeadingPortal(RenderablePortalWall Wall, NeighborsToRender From);
