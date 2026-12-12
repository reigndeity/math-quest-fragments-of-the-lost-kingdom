# Math Quest: Fragments of the Lost Kingdom

A mobile math RPG for learners of basic algebra. The player answers math questions to fight the creatures of the
realm of Axiom: a right answer is an attack, a wrong answer lets the enemy hit back and a guide explains the solution.

**Status:** the core prototype is done. Act 1 (*The Overgrown Valley of Variables*) is complete with 10 levels,
10 enemies, about 600 questions and a boss; Acts 2 to 5 exist as locked placeholders. Everything a new act needs is
data, so adding content does not require new systems (see [the content guide](docs/CONTENT_GUIDE.md)).

## Requirements

| | |
|---|---|
| Unity | **6000.3.8f1**, Universal Render Pipeline (2D renderer) |
| Platform | **Android, portrait.** Tested in the Device Simulator as a Google Pixel 5. |
| Paid assets in the project | TEXDraw (math rendering), Text Animator (Febucci), Pixel Arsenal (effects) |
| Optional | .NET SDK (for the command-line compile check in [CLAUDE.md](CLAUDE.md)), Unity MCP (for AI assistants) |

## Getting started

1. Open the `Math Quest` folder (not the repository root) in Unity Hub with Unity 6000.3.8f1.
2. Open `Assets/Math Quest/Scenes/Menu.unity` and press Play. **Menu is the first scene**; there is no boot scene.
3. Use the Device Simulator with a portrait phone (Pixel 5) to see the real layout.

| Scene | What it is |
|---|---|
| `Scenes/Menu` | Title, character creation, intro cutscene, act selection, level map, settings, about. Build index 0. |
| `Scenes/Battle` | The battle, loaded from the level map. Build index 1. |
| `Scenes/Demos/EnemyAttackTest` | Test bench: play any attack of any character, see dissolves. Not in the build. |
| `Scenes/Demos/TransitionShowcase` | Try the screen transition styles. Not in the build. |

## Documentation

| Read this | For |
|---|---|
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | How the game is put together: scenes, scripts, data, the battle flow |
| [docs/CONTENT_GUIDE.md](docs/CONTENT_GUIDE.md) | Step by step: add questions, levels, an act, enemies, attacks, music, art |
| [docs/CONVENTIONS.md](docs/CONVENTIONS.md) | Folder layout, naming, code style, Unity rules that are easy to break |
| [CLAUDE.md](CLAUDE.md) | Working rules for AI coding assistants (and a quick start for people too) |
| [docs/Math Quest Act 1 Question Bank.pdf](docs/Math%20Quest%20Act%201%20Question%20Bank.pdf) | The research group's source for Act 1's questions |

## Repository layout

```
Math Quest/                   the Unity project (open this folder)
  Assets/Math Quest/          all of the game's own content
  Assets/Math Quest/ImportedAssets/   third-party packages (TEXDraw, Febucci, Pixel Arsenal)
docs/                         the documents above
tools/compile-check/          compiles the scripts without opening Unity (python tools/compile-check/compile_check.py)
tools/pixel-font/             builds the MQPixel font used for math (see its script header)
```
