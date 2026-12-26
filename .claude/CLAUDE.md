# CLAUDE.md

.NET 10 software portal renderer for Doom (ID Tech 1) and Build (Duke Nukem 3D) maps.
`SoftwareRenderer` is the entry point; `RenderingEngine/Rendering/PortalRenderer.cs` orchestrates the render passes.

## Verifying changes

- If real game data is needed, check `Tests/testsettings.local.json` for the WAD (`DoomDirectory`) and GRP (`DukeNukemDirectory`) folders, or ask.
- Asset-dependent tests skip when those directories are not set; report skips.
- For rendering changes, run `frame-hash record` before editing and `frame-hash compare` after, with the same arguments:

```bash
# Doom (add --pwad for a custom WAD)
dotnet run --project RegressionTools -c Release -- frame-hash record --iwad /path/to/doom.wad --map E1M1 --baseline RegressionTools/Baselines/e1m1.txt
# Build (--grp takes the folder containing DUKE3D.GRP)
dotnet run --project RegressionTools -c Release -- frame-hash record --grp /path/to/duke3d --map E1L2 --baseline RegressionTools/Baselines/e1l2.txt
```

## Code

- Performance over safety.
- SIMD (Vector intrinsics) with scalar fallback.
- Use `Unsafe`, `MemoryMarshal` and other high-performance helpers.
- Avoid GC: use the pools in `Tooling`, including for SIMD-aligned buffers.
- Prefer immutable types (readonly structs, sealed records/classes).
- Prefer native casts (`float.ConvertToIntegerNative<int>`, `Vector.ConvertToInt32Native`).
- Suffixes: pointers `Ptr`, ref pointers `Ref`, vectors `V`.
- No redundant comments.
- In LLM-written classes/structs, end the top-level `<summary>` with "AI Assisted" (not needed for moves or renames).

## Git

Read-only commands only. Never stage, commit, push or otherwise change repo state.
