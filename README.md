## Project Overview

**DotNetPortalRenderer** is a .NET 10 software-based portal rendering engine that renders maps from the Doom (ID Tech 1) and Build (Duke Nukem 3D) game engines. It implements a classic portal-based raycasting renderer—a rendering technique that divides 3D space into sectors (rooms) connected by portals (passages between rooms).

The renderer runs in software (no GPU rendering), using SIMD/vectorized operations for performance. It renders to a BGRA framebuffer that gets uploaded to an OpenGL texture each frame.

### Screenshots

| ![DN3D 1](docs/images/duke_nukem.png) | ![DN3D 2](docs/images/duke_nukem_2.png) |
|------------------------|------------------------|
| ![Doom 1](docs/images/doom.png) | ![Doom 2](docs/images/doom_2.png) |

### Project Structure

The solution contains 10 projects:

1. **RenderingEngine** - Core portal rendering library
   - Implements the `PortalRenderer` class (main rendering loop)
   - Portal-based sector traversal and depth-based rendering
   - Per-stage passes in `Rendering/`: `Walls/`, `Flats/`, `Skybox/`, `Sprites/` and `Mirrors/`
   - Multithreaded rendering in vertical screen strips (`StripRenderer`, `Threading/`) and per-pixel core renderers (`Pixels/`)
   - Handles raycasting, texture mapping, and shading

2. **SoftwareRenderer** - Cross platform application
   - Uses OpenTK for the window and OpenGL upload, SkiaSharp, and System.CommandLine for arguments

3. **SoftwareRendererModels** - Map and asset types, and the geometry queries on them

4. **Loading** - Turns game files into the types the engine uses
   - `GameLoader.Load` returns a `LoadedGame`, which the application passes to `GameSession`
   - Neither `Loading` nor `RenderingEngine` references the other

5. **DoomAssetLoader** - Doom WAD/PWAD file parsing
   - Supports both classic binary format and UDMF (text-based) maps

6. **BuildAssetLoader** - Duke Nukem 3D GRP file parsing
   - Loads GRP files and extracts maps, textures, sprites

7. **Tooling** - General-purpose utilities shared across projects

8. **Tests** - Unit tests (XUnit)

9. **Benchmark** - Performance benchmarks (BenchmarkDotNet)
   - Benchmarks for rendering operations, vector operations, and math functions

10. **RegressionTools** - Manual, asset-dependent regression tools
   - `frame-hash record|compare` renders fixed views and checks the frame hashes against a baseline
   - `walk record|compare` plays scripted input through `GameSession` and `RenderHost` and checks every frame
   - Window smoke-test scripts in `Scripts/` (Windows only)

### Rendering Pipeline

The core rendering happens in `GameSession`, `RenderHost` and `GameRenderingThread`:

1. **GameSession** (`RenderingEngine/GameSession.cs`) and **RenderHost** (`RenderingEngine/RenderHost.cs`)
   - `GameSession` holds the loaded map, its current state (`WorldState`) and the player, and applies `PlayerInput` through `PlayerController`
   - `RenderHost` starts, stops and restarts the `GameRenderingThread`
   - The application translates keys into `PlayerInput`

2. **GameRenderingThread** (`RenderingEngine/GameRenderingThread.cs`)
   - Runs renderer on a background thread (long-running task)
   - Synchronizes frame rendering with main UI thread via semaphores
   - Returns BGRA framebuffer pointer for OpenGL texture upload

3. **StripRenderer** (`RenderingEngine/Rendering/StripRenderer.cs`)
   - Splits the screen into vertical strips (2 for now), each with its own `PortalRenderer` and thread
   - The strips share the map, the textures and the frame buffer, and wait for each other once per frame
   - In the app each thread is kept on a core of its own, on Linux and Windows, where the cores run two threads

4. **PortalRenderer** (`RenderingEngine/Rendering/PortalRenderer.cs`)
   - Draws one strip, or the whole screen, on a single thread
   - **Key methods: `DrawFrame()` and `DrawSectors()`** - Portal-based breadth-first rendering by depth:
     1. Start with player's sector
     2. For each depth level: render all walls in queued sectors
     3. Calculate visible floor/ceiling bounds using raycasting
     4. Render floors and ceilings within visible bounds
     5. Cache the depth and render window for sprites, and record transparent (middle texture) portal walls
     6. Queue connected sectors through portal walls for the next depth (mirrors lead into mirrored copies of sectors)
     7. After all depths: render sprites and transparent textures

### Running

```bash
# Load a Doom map
dotnet run --project SoftwareRenderer -- --map E1M1 --iwad /path/to/doom.wad

# Load a Doom map with custom PWAD
dotnet run --project SoftwareRenderer -- --map E1M1 --iwad /path/to/doom.wad --pwad /path/to/custom.wad

# Load a Duke Nukem 3D map
dotnet run --project SoftwareRenderer -- --map E1L2 --grp /path/to/duke3d/folder
```

On processors whose cores run two threads, each render thread is kept on a core of its own. Add `--no-pinning` to leave that to the system, for example if other programs keep the processor busy.

### FAQ

**Why?** 

To learn how to write high performance C# code, to learn SIMD, and learn how old games rendered their environments.

**Is this a port of ID Tech or Build Engine to C#?**

No. This is largely my own work / design.

### Project Documents

- [License](LICENSE)
- [Attribution](ATTRIBUTION.md)
- [Contributing](CONTRIBUTING.md)
- [Code of Conduct](CODE_OF_CONDUCT.md)

### AI Use Disclosure

Claude Haiku and Sonnet were used.
