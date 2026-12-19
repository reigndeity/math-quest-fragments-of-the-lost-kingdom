# Conventions

How the project is organised and named, and the Unity rules that are easy to break. Paths are relative to
`Math Quest/Assets/Math Quest/`.

## Folders

```
Animations/   Characters/ (PlayerModel, EnemyModel), Battle/, Menu/   one folder per animated object
Art/          Sprites/ (the sheets), Videos/
Audio/        Act1/ (Music, SFX), Music/, UI/, Battle/, Dialogue/
Data/         one folder per Resource kind (ActResource, LevelResource, QuestionResource, ...)
Fonts/        TextMeshPro fonts
ImportedAssets/   third-party packages, left as they came (demos removed)
Prefabs/      Characters/ (Player, Enemies/Act1, AnchorVFX), UI/ (Menu, Battle, Shared, Tutorials), VFX/ (Player, Enemy, Ambience)
Resources/    only what code loads by name: Config/, Systems/, VfxResource/
Scenes/       Menu, Battle, Demos/
Scripts/      see ARCHITECTURE.md; Editor/ is the editor-only assembly
Shaders/      UI shaders and their materials (pixel dissolve, additive, glow pulse, wind ripple)
```

New content goes **per act**: `Audio/Act2/`, `Prefabs/Characters/Enemies/Act2/`, sheets `UI_ACT_2`, `ENEMIES_ACT_2`.

## Naming

| Kind | Pattern | Example |
|---|---|---|
| Resource assets | `<Kind>_<Act>_<Name or number>` | `LevelResource_Act1_10`, `CharacterResource_Enemy_Act1_PyreWisp`, `QuestionResource_Act1_Easy_42` |
| Question and its answer | same number | `QuestionResource_Act1_Easy_42` + `AnswerResource_Act1_Easy_42` |
| Pools | `QuestionPool_<Act>_<Topic>_<Difficulty>` | `QuestionPool_Act1_Evaluating_Moderate` |
| Cutscenes | `CutsceneResource_<Act>_<Level>` | `CutsceneResource_Act1_1` |
| Effect materials | `<Effect>_<Enemy or use>` | `GlowPulse_Eyes`, `GlowPulse_BrambleGems`, `WindRipple_Wisp` |
| Skills / effects | `SkillResource_<Side>_<Attack>[_<Enemy or V2>]`, `VFX_<Side>_<Attack>…` | `SkillResource_Enemy_Pound_FractalBramble` |
| Enemy prefabs | `Enemy_<Act>_<RealName>` | `Enemy_Act1_Scorchmoss` |
| Sprite sheets | UPPER_SNAKE by group | `UI_ELEMENTS`, `ENEMIES_ACT_1` |
| Sprites in a sheet | UPPER_SNAKE by what it is | `UI_ICON_MUSIC_OFF`, `ENEMY_ACT1_GNARL`, `ASKER_FRAME_BACK` |
| Audio | `BGM_…`, `SFX_<GROUP>_…` | `BGM_ACT1_BOSS`, `SFX_UI_CLICK_1` |
| Animation clips | `<Object>_<Action>` | `PlayerModel_Attack_Cast`; the state inside the controller is just `Attack_Cast` |
| Scripts | the class name, by role (see ARCHITECTURE.md) | `PauseController`, `HealthBarView` |

Use the enemies' real names (Verdant Wisp, Gnarl, Fractal Bramble…), never placeholders like Wisp_V1 or Boss.

## Code style

Enforced by `Assets/Math Quest/.editorconfig` (Rider, Visual Studio and VS Code read it):

- **Braces always**, each on its own line (Allman), even around one line.
- 4 spaces, System usings first, usings outside the namespace.
- **The namespace matches the folder** under `Scripts`: `Scripts/UI/LevelMap/LevelNode.cs` is
  `namespace MathQuest.UI.LevelMap`.
- **One role per script**, named by its role (`…Resource`, `…Controller`, `…View`/`…Panel`, `…Manager`/`…System`).
- **Comments explain why, not what.** One short `<summary>` per class; a comment inside code only when the reason is
  not obvious or something would break. No section banners, no commented-out code.
- **Tooltips are one line.** They are the documentation designers see in the Inspector.
- **File length:** a long file is fine if it does one job; split only when it clearly does two. Editor scripts are exempt.
- No new packages for patterns (no DI frameworks, no async libraries); keep it simple.

## Unity rules that are easy to break

- **A MonoBehaviour's or ScriptableObject's class name must match its file name** (`LevelNode` in `LevelNode.cs`).
  Otherwise Unity silently stores a copy of the class name in the scene, and renaming the namespace later breaks the
  component. One class per file for components.
- **Move and rename assets inside Unity**, or move the `.meta` file with them. The `.meta` holds the asset's id; every
  scene and prefab points at that id, not at the path.
- **`Resources/` is only for things loaded by name.** Everything in it ships in every build and is indexed at startup.
- **Editor-only code goes in `Scripts/Editor`** (its own `MathQuest.Editor` assembly). An `Editor` folder anywhere
  else inside `Scripts` would be compiled into the game and break the build.
- **New `Sfx` ids go at the end of the enum**; the AudioLibrary stores them by number.
- **Do not rename a sprite's id or delete a sprite from a sheet** without checking what uses it (search the project
  for the sheet's guid plus the sprite's id).
- **Don't edit or save scenes while in Play mode**, and save a scene before tools change it from outside.
- **Canvases** use Scale With Screen Size, reference 978.29 × 2119.63, Expand. `BattleCameraFit` keeps world-space
  effects the same size as the UI on any phone shape.
