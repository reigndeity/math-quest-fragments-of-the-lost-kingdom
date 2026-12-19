# Architecture

How Math Quest is put together. Paths are relative to `Math Quest/Assets/Math Quest/`.

## The game in one picture

```
Menu scene                                                Battle scene
  Main menu ─► Character creation ─► Intro cutscene         Level cutscene (optional) ─► Start dialogue
      │                                   │                 ┌─► Question ─► Answer ─┬─ right: player attacks
      └──────────────► Act selection ◄────┘                 │                      └─ wrong: enemy attacks,
                            │                               │                         guide explains + practice
                       Level map ─► Level info ─► Play ───► └── until one side has no hearts
                            ▲                                         │
                            └────────── results (stars, best time) ◄──┘
```

The Menu's intro cutscene plays once, for a new player. A **level cutscene** is a conversation set on a level
(`LevelResource` **Intro Cutscene**) that plays at the start of that level's battle, every time.

Moving between screens inside the Menu scene switches panels on and off; moving between scenes goes through
`SceneLoader` with the pixel `ScreenTransition` covering the swap.

## Scripts

All game code is in `Scripts/`, one assembly (`MathQuest.Runtime`) plus an editor-only one (`Scripts/Editor`,
`MathQuest.Editor`). **The namespace always matches the folder**: `Scripts/Battle/Flow/X.cs` is
`namespace MathQuest.Battle.Flow`.

| Folder | What lives there |
|---|---|
| `Core/` | Game-wide services: `SceneLoader`, `ScreenTransition` + `ScreenWipe`, `Haptics`, `StartupSettings` |
| `Core/Save/` | `SaveSystem` (the save file), `PlayerProfile`, `GameSettings` (volumes, haptics), `LevelSession` (what is being played right now) |
| `Audio/` | `AudioManager` (music with beat-synced blends, sound effects, heartbeat), `AudioLibrary` (every clip), `Sfx` (sound ids) |
| `Data/` | The ScriptableObject definitions ("Resources", see below) and their enums, plus `GameConfig` |
| `Battle/Flow/` | `BattleController` (the battle itself), `BattleDialogueController`, `CutscenePlayer` (a level's cutscene), `MatchEndController` (results), `PauseController`, `TutorialController` |
| `Battle/Characters/` | Showing the player, enemy and guide: `CharacterAssetConfig`, health views, `IdleMotion`, `AttackLunge`, animation events |
| `Battle/Answers/` | The answer inputs (multiple choice, number keypad, expression builder), the calculator, the question box, `QuestionSimilarity` |
| `Battle/Dialogue/` | `DialogueChatBox`: the speech bubble that types text and math |
| `Battle/Vfx/` | `VfxManager` (plays a skill's effect steps and camera shakes), anchors, camera fit, background layers, parallax, blur |
| `Battle/Tutorials/` | The looping demos shown the first time the player meets each answer type |
| `UI/Menu/`, `UI/ActSelection/`, `UI/LevelMap/` | The Menu scene's screens |
| `UI/Common/` | Small reusable UI pieces: toggle buttons, layout groups, swipe handler, curved text |
| `Testing/` | Developer tools: `BattleDebugController`, `AnswerHint`, `EnemyAttackPreview`, `TransitionShowcase` |
| `Editor/` | Editor windows and inspectors (see below) |

### One role per script

| Role | Name | Does |
|---|---|---|
| Data | `…Resource` | A ScriptableObject holding designed data, no behaviour beyond simple lookups |
| Controller | `…Controller` | Runs a flow and decides what happens next |
| View / panel | `…View`, `…Panel` | Shows state and reports input; no game rules |
| Service | `…Manager`, `…System`, static classes in `Core` | One game-wide helper, reached statically |
| Component | plain name | A small reusable behaviour (`IdleMotion`, `SwipeHandler`) |

## Data ("Resources")

"Resource" is this project's word for a designed data asset: one ScriptableObject class per kind, one folder per kind
under `Data/`, numbered assets (`LevelResource_Act1_3`). They reference each other, so a value lives in one place.

```
ActResource ── levels[] (with map positions) ──► LevelResource ── questionPools[] ──► QuestionPool (Fixed or Weighted)
   │  island, map art, banner, music,               │  enemy, hearts, star times,             │
   │  battle backgrounds, ambience                  │  start / victory / defeat dialogue,     ▼
   │                                                │  optional battle music          QuestionResource ── answer ──► AnswerResource
   │                                                ▼                                    topic, difficulty,        (MultipleChoice /
   │                                       CharacterResource ── skills by difficulty ──►  question text,             NumberAnswer /
   │                                          prefab, name, hearts,       SkillResource   encourage / taunt /        ExpressionBuilder)
   │                                          asker picture, dissolve       │             solution lines,
   │                                                                        ▼             explained by guide
   │                                                                  VfxResource (by id)
   │                                                                     steps: spawn effect / camera shake
   └─► GuideResource (the Magical Guide Book): practice lines, practice pools

LevelResource ── intro cutscene (optional) ──► CutsceneResource: the character's faces and effects, the lines
```

| Resource | Folder | Notes |
|---|---|---|
| `ActResource` | `Data/ActResource` | One per act. Edit its level map in **Math Quest > Act Level Designer**. |
| `LevelResource` | `Data/LevelResource` | One per level. Pools are used in order; the battle tops the list up with spares so it never runs out. |
| `QuestionPool…Resource` | `Data/QuestionPool` | Fixed (a hand-picked list) or Weighted (random by weight). Act 1 has one pool per topic and difficulty. |
| `QuestionResource` + `AnswerResource` | `Data/QuestionResource/<Difficulty>`, `Data/AnswerResource/<Difficulty>` | One question asset and one answer asset per question, same number in the name. |
| `CharacterResource` | `Data/CharacterResource` | The player (boy and girl prefabs) and each enemy. |
| `SkillResource` | `Data/SkillResource` | An attack: animation trigger, sound, and the id of its `VfxResource`. |
| `VfxResource` | `Resources/VfxResource` | An effect timeline. Must stay in this folder: skills find effects by id at runtime. Edit in **Math Quest > VFX Editor**. |
| `GuideResource` | `Data/GuideResource` | The guide's pictures, lines and practice settings. |
| `CutsceneResource` | `Data/CutsceneResource` | A level's conversation between the player and a character: the character's faces and effect sprites, and the lines. |

### What lives in `Resources/`

Unity's `Resources` folder ships everything inside it and lets code load it by name, so it only holds what the code
loads that way:

| Asset | Loaded by |
|---|---|
| `Resources/Config/AudioLibrary` | `AudioManager` |
| `Resources/Config/GameConfig` | anything (`GameConfig.Current`): target frame rate, hearts or health bar |
| `Resources/Systems/ScreenTransition` | `ScreenTransition` (it creates itself the first time a scene needs it) |
| `Resources/VfxResource/*` | `VfxManager` (every effect, matched by id) |

Everything else is linked directly from scenes, prefabs and other resources.

## The Battle scene

What each top-level object is and what controls it. The objects under the second `=====` line hold the battle's
controllers; everything above is what the player sees.

| Object | What it is | Controlled by |
|---|---|---|
| `MainCamera` | The camera; `BattleCameraFit` keeps world-space effects the same size as the UI on any phone | |
| `BattleCanvas` | The battlefield: `Environment` (background layers, ambience, tilt parallax) and `BattleArea` (each side's model, shadow, name, hearts and dialogue holder), plus `TapArea`, the full-screen button that moves dialogue on | `BattleController`, `BattleDialogueController` |
| `AnswerCanvas` | The blur, the pause button, the calculator button, and `QuestionAndAnswerHolder` (question box, answers, submit) | `BattleController`, `PauseController`, `CalculatorToggle` |
| `UiCanvas` | Overlays: `GuideBookHolder`, `CutsceneDialogue`, `TutorialPanel`, `PausePanel`, `MatchEndPanel` | each panel's own script, `MatchEndController` |
| `BattleController` | Runs the battle; also holds `CharacterAssetConfig`, `VfxManager`, `CalculatorToggle` | |
| `BattleDialogueController`, `BlurBackdropController` | Dialogue lines and their chat boxes; the blur behind questions and cutscenes | |
| `DebugController` | Developer options (show the answer, force a skill, play a test level) | |

**The overlays can be left on or off while editing.** When the battle loads, `BattleController` hides the guide,
cutscene, tutorial and question panel, and `PauseController` hides the pause panel; `MatchEndController` and
`CalculatorToggle` hide theirs. Each one switches itself on when it is needed. The scene is saved with them off, so
opening it shows the battlefield as the battle starts: switch a panel on to work on it. A new overlay should follow the
same rule: its owner hides it when the battle loads, and its script never switches itself off in `Awake` (that would
undo the first time it is shown).

## The battle

`BattleController` reads the level from `LevelSession` (set by the level map), builds the question list, then:

1. **The level's cutscene** plays, if it has one, before the names and hearts appear. `CutscenePlayer` (on
   `UiCanvas/CutsceneDialogue` in the Battle scene) brings in the blur and both portraits; the lines type into the
   scene's `DialogueBox` through `BattleDialogueController`, sized by its **Cutscene Box** settings. The speaker
   brightens and the listener dims, the character's face changes per line, Sigh and Exclaim effects play, and the
   music is lowered until it ends.
2. **Start dialogue** plays.
3. **A question opens:** the blur comes in, the question box types the question, the answer input for its type
   (`AnswerResource`) appears. The first time an answer type is met, its tutorial shows first.
4. **Right answer:** optional encourage line, the player's skill for that difficulty plays, the enemy loses a heart.
5. **Wrong answer:** optional taunt, the enemy attacks, the player loses a heart. Then the guide explains the
   solution and runs **practice**: similar questions (`QuestionSimilarity`) until the player gets one right.
   Practised questions are not asked again in that battle.
6. Repeat until one side has no hearts, then the **victory or defeat dialogue** and the **results screen**
   (stars by answering time, best time, saved by `SaveSystem`).

Only the seconds the question panel is open count as answering time. A level's hearts, star times, cutscene, dialogue,
enemy and music all come from its `LevelResource`; the battle code is the same for every act.

## Saving

`SaveSystem` writes one JSON file, `savegame.json` in `Application.persistentDataPath`, through a temporary file so a
crash never leaves a broken save. It holds the chosen character and name, each level's best stars and time, and which
tutorials have been seen. Settings (volumes, haptics) are separate, in `GameSettings` (PlayerPrefs).

## Editor tools

| Menu | What it does |
|---|---|
| **Math Quest > Act Level Designer** | Place an act's levels on its map picture, preview exactly as the game shows it |
| **Math Quest > VFX Editor** | Build and preview attack effects as a timeline of steps |
| **Math Quest > Screen Transition** | Pick the transition style and see where transitions are used |
| Custom inspectors | `CharacterResource`, `SkillResource`, `VfxResource`, and a question-pool drawer on levels |
| `IdleMotion` | Its **Preview In Editor** toggle plays the idle outside Play mode |

## Third-party code

| Package | Used for |
|---|---|
| TEXDraw (`ImportedAssets/TEXDraw`) | All math text: questions, answers, dialogue. The MQPixel font in `TEXDraw/Fonts/User` is built by `tools/pixel-font`. |
| Text Animator (`ImportedAssets/Febucci`) | Typewriter and text effects in dialogue |
| Pixel Arsenal (`ImportedAssets/Pixel Arsenal`) | The source of the attack effects (copied and recoloured into `Prefabs/VFX`) |
| Unified Universal Blur (package) | The blur behind the question panel: a renderer feature on `System (Unity)/Settings/Renderer2D` |
| Unity MCP (package) | Lets AI assistants drive the editor; not used by the game |
