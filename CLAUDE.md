# Working on Math Quest (for AI assistants and new developers)

Read [README.md](README.md) first, then [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md). For a content task, the recipe is
in [docs/CONTENT_GUIDE.md](docs/CONTENT_GUIDE.md); for names and style, [docs/CONVENTIONS.md](docs/CONVENTIONS.md).

## Quick facts

- Unity **6000.3.8f1**, URP 2D, **Android portrait**; test in the Device Simulator as a Pixel 5.
- The Unity project is the `Math Quest/` folder; the game's own content is `Math Quest/Assets/Math Quest/`.
- **Menu is the first scene** (no boot scene). Battle is loaded from the level map.
- UI scale: **1 art pixel = 10 UI units**. Canvases: Scale With Screen Size, 978.29 × 2119.63, Expand.
- Each act has **one map picture** for its whole level map.
- Game code: `Scripts/` (assembly `MathQuest.Runtime`), editor code: `Scripts/Editor` (assembly `MathQuest.Editor`).
  Namespace = folder.
- Paid third-party assets: TEXDraw, Text Animator, Pixel Arsenal. Don't modify `ImportedAssets/`; copy what you need.

## How to work here

- **Small steps.** One change at a time, then compile and let the developer test it in Unity before the next.
- **Don't commit, push or merge unless asked.** Suggest a short commit title instead.
- **Check Unity's state before touching scenes:** never edit or save a scene while the editor is in Play mode, and
  don't overwrite a scene that has unsaved changes in the editor (ask first).
- **Keep `.meta` files with their assets.** Moving or renaming outside Unity must move the `.meta` too, or every link
  to that asset breaks. Never regenerate a `.meta` for an existing asset.
- **Editing Unity YAML directly** (scenes, prefabs, assets) is fine for small, exact changes. Split documents on
  `--- !u!` lines, change only what you mean to, and keep the file's line endings. Prefer the Unity editor (or Unity
  MCP) for anything structural, such as reparenting objects inside prefabs.
- **A component's class name must match its file name.** See CONVENTIONS.md for why.
- **Find what uses an asset before deleting it:** search every `.unity`, `.prefab`, `.asset`, `.anim`, `.controller`,
  `.mat` and `ProjectSettings` file for its guid (and, for a sprite in a sheet, its sprite id).
- **Don't add packages or frameworks** for code patterns. Keep the code plain C# and Unity.
- **Comments explain why, tooltips are one line, braces always** (`.editorconfig` enforces the formatting).

## Checking your work

- **Compile without Unity:** `python tools/compile-check/compile_check.py` (needs the .NET SDK). It builds both
  assemblies from the scripts on disk and prints any errors.
- **In Unity:** after changing scripts, Unity recompiles when its window has focus; check the Console for errors.
- **Play-test** the flow you touched: Menu → act selection → level map → a battle (right and wrong answers, pause,
  win and lose) is the usual round trip. `Scenes/Demos/EnemyAttackTest` covers attacks and enemies.

## Unity MCP

The repository's `.mcp.json` points AI tools at the Unity MCP server (`http://127.0.0.1:8080/mcp`), from the
`com.coplaydev.unity-mcp` package. With Unity open and the server running, an assistant can read the editor state,
refresh assets, read the Console, and inspect or edit scenes. Check `mcpforunity://editor/state` (Play mode,
compiling) before changing anything. Use its `execute_code` only when the developer asks for it.
