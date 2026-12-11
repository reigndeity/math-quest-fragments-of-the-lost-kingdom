# Script refactor plan

Stage 1 (folders and namespaces) is done. Behaviour stays the same in every stage: this is structure, formatting and comments only,
plus splitting the two oversized files.

## What the audit found

- **109 scripts, about 19,600 lines** (14,800 of them code).
- **1,767 comment lines** (`//` and `///`) plus **532 tooltips over 584 lines**. Many comments retell what the next line
  already says, and long multi-line tooltips push the code down. That is the "unreadable" feeling.
- **About 1,900 `if` / `for` / `while` bodies without braces**, against the guideline's always-braces rule.
- **Two files over 1,000 lines:** `BattleController.cs` (1,380) and `DialogueChatBox.cs` (1,080).
- **Namespaces already match folders** (`MathQuest.Battle`, `MathQuest.UI`...), but the folders themselves are too
  broad: `Battle` holds 41 unrelated scripts (characters, answer panels, VFX, tutorials, dialogue, test tools).
- Nothing stores class names in data (no `SerializeReference`), so moving scripts and changing namespaces cannot break
  assets: scenes and prefabs point at scripts by ID.

## Guidelines adopted from the work guidelines

| Guideline | Here |
|---|---|
| Namespace follows the folder under `Scripts` | Yes: `Scripts/Battle/Answers/X.cs` is `namespace MathQuest.Battle.Answers` |
| Braces always, Allman style | Yes, applied by the formatter (not by hand) |
| Comments explain *why*, not *what*; no redundant or noise comments | Yes: the main clean-up |
| No commented-out code | Yes |
| Files below 1,000 lines | Only as a smell check: a long file is fine if it does one job; editor scripts are exempt |
| `default` for serialized fields with no value | Yes, where a field has no starting value |
| Keep it simple; boy scout rule | Yes: no new packages, no new frameworks |
| Code analysis, nullable structs, log levels, enum flags | Already fine or not applicable; nothing to change |

Not adopted: anything tied to the work project's own architecture or packages.

## The pattern: one role per script, named by its role

The game already has a clear shape; the plan makes it consistent and visible:

| Role | Suffix | What it does | Examples |
|---|---|---|---|
| Data | `…Resource` | A ScriptableObject that only holds designed data | `LevelResource`, `SkillResource` |
| Controller | `…Controller` | Runs a flow: decides what happens next | `BattleController`, `PauseController` |
| View | `…View` / `…Panel` | Shows state and reports input; no game rules | `HealthBarView`, `MultipleChoicePanel` |
| Service | `…Manager` / `…System` | One game-wide helper, reached statically | `AudioManager`, `SaveSystem`, `ScreenTransition` |
| Component | plain name | A small reusable behaviour | `IdleMotion`, `SwipeHandler`, `FlowLayoutGroup` |

## Proposed folders

```
Scripts/
  Core/                 game-wide services and startup (was Bootstrap)
    Save/               SaveSystem, PlayerProfile, GameSettings, LevelSession
  Audio/
  Data/                 the ScriptableObject definitions and their enums
  Battle/
    Flow/               BattleController (split), BattleDialogueController, MatchEndController, PauseController,
                        TutorialController
    Characters/         CharacterAssetConfig, CharacterAnimationEvents, AttackLunge, IdleMotion, GuideStage,
                        HealthBarView, HeartHealthBar, HeartRowLimiter, HeartView
    Answers/            the answer panels and question box: ExpressionBuilder*, MultipleChoice*, NumberKeypad*,
                        Calculator*, OptionChoiceView, QuestionIndicator, QuestionSimilarity, *Fitter
    Dialogue/           DialogueChatBox (split)
    Vfx/                VfxManager, VfxAnchors, VfxMover, ParticleAnimEvent, BattleCameraFit, BattleBackgroundLayers,
                        TiltParallax, BlurBackdropController
    Tutorials/          TutorialDemo and the three tutorial demos
  Testing/              EnemyAttackPreview, TransitionShowcase, BattleDebugController (test tools)
  UI/
    Menu/               MainMenuView, MainMenuIntro, CharacterCreationView, IntroCutscene, WatchIntroButton,
                        SettingPanelView, VolumeSettingsView, ResetSaveButton, MenuNavigation
    ActSelection/       ActSelectionView, AboutActView
    LevelMap/           LevelMapView, LevelNode, LevelInfoPanel, LevelSelectionView, LevelStarTap, ActBannerView,
                        LevelMapAmbience
    Common/             AnimatorBoolButton, PanelToggleButton, IconToggleButton, SwipeHandler, CurvedText,
                        FlowLayoutGroup, RadialLayoutGroup, RepeatingBackground
Editor/                 unchanged (its own assembly)
```

## Comment rules for the clean-up

- **Keep:** one short `<summary>` per class saying what it is for; comments that explain *why* something is done a
  certain way, or warn about a trap (for example the ordering tricks in the battle flow).
- **Remove:** comments that restate the code, section banners, end-of-block notes, stale notes, commented-out code.
- **Tooltips:** stay (they are the documentation designers see in the Inspector) but become one short line each.

## Stages (compile and play-test after each, and commit each)

1. **Folders and namespaces.** Move the scripts, set each namespace to its folder, fix the `using` lines.
   Low risk: compile errors show exactly what to fix; data cannot break.
2. **Braces and formatting.** Add an `.editorconfig` with the brace rules and run the .NET formatter (already
   installed with the .NET SDK, nothing to download). Mechanical and exact.
3. **Comments and tooltips,** folder by folder, compiling after each folder.
4. **Big files: review only.** `BattleController` and `DialogueChatBox` are split only if, after the comment clean-up,
   one clearly does more than one job. Length alone is not a reason, and editor scripts are never split for size.
