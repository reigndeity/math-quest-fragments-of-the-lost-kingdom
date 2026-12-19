# Content guide

Step-by-step recipes for adding content. Nothing here needs code. Paths are relative to `Math Quest/Assets/Math Quest/`.
Follow the naming in [CONVENTIONS.md](CONVENTIONS.md); the quickest way to get every field right is usually to
**duplicate an existing asset** (Ctrl+D) and change it.

## Questions

A question is two assets: a `QuestionResource` (the text and dialogue) and an `AnswerResource` (how it is answered).

1. Create the answer in `Data/AnswerResource/<Difficulty>/` (**Create > Math Quest > Resources**):
   - **Multiple Choice Answer Resource:** the options, in the order shown, and the index of the right one (0 = first).
     Vary where the right answer sits; options are not shuffled.
   - **Number Answer Resource:** the value, plus any alternate values that also count (0.5 for 1/2).
   - **Expression Builder Answer Resource:** the tiles, the slots, and every accepted arrangement of tile ids.
     Tick **Word Tiles** for verbal phrases. Keep to the slot limit the inspector warns about.
2. Create the question in `Data/QuestionResource/<Difficulty>/`: act, difficulty, topic, the question text, the answer,
   **Explained By Guide** (the guide book), and the dialogue lists:
   - **Encourage** (after a right answer, optional), **Taunt** (after a wrong one, optional),
   - **Solution** (after a wrong one): the guide's step-by-step explanation.
3. Add it to a pool (below). A question that is in no pool is never asked.

**Writing math:** put math between `$…$` (TEXDraw syntax), for example `$\frac{x+5}{2}$`, `$-2x^2+5$`. Long
equations wrap at their `=` signs in dialogue. Test new syntax in the EnemyAttackTest or Battle scene.

**Topic** matters for practice: after a wrong answer the guide practises questions with the same topic and answer
type, preferring the same difficulty. Keep topic names identical across an act's questions.

## Question pools

`Data/QuestionPool/` holds bags of questions that levels draw from.

- **Weighted pool:** random picks by weight (0 = never), a count, and whether repeats are allowed. Act 1 uses one per
  topic and difficulty, for example `QuestionPool_Act1_Translating_Moderate`.
- **Fixed pool:** a hand-picked list, asked as written (all, or the first N), optionally shuffled.

A level can override a pool's count. The battle never repeats a question the player has seen this session until that
pool is used up, and adds spares automatically so a long battle never runs out.

## Levels

1. Duplicate a `Data/LevelResource/LevelResource_Act1_N` asset and renumber it.
2. Set: the **enemy** (a `CharacterResource`), **enemy hearts** and **player hearts** (0 uses the character's own),
   optional **battle music** (a boss theme, for example), an optional **intro cutscene** ([Cutscenes](#cutscenes)),
   the **star times** (seconds of answering time for 3 and 2 stars), the **start, victory and defeat dialogue**, and
   the **question pools** in the order they are used.
3. Add it to its act (next section) and place it on the map.

## Cutscenes

A cutscene is a conversation between the player and a character (the old man in Level 1) that plays before a level's
battle, over a blur, with both portraits on screen.

1. Add the character's faces to a sheet in `Art/Sprites/Characters` (like `CHARACTERS_OLD_MAN`): **Calm**, **Smile**
   and **Excited** cut on the same size canvas, aligned at the bottom, so swapping faces never shifts the picture. The
   **Sigh** puff and **Exclaim** lines are separate sprites.
2. Create a `CutsceneResource` in `Data/CutsceneResource/` (**Create > Math Quest > Resources > Cutscene Resource**),
   named after its level (`CutsceneResource_Act1_1`), and set the five sprites.
3. Write the **lines** in order. Each has a **speaker** (Player or Character), the **text** (`$…$` for math, Enter for a
   new line), the character's **pose**, and an **effect** (None, Sigh, Exclaim). Pose and effect only apply to the
   character's lines; on the player's lines the character keeps the face it had. Use Exclaim with the Excited face.
4. Set it as the level's **Intro Cutscene**. It plays every time the level starts.

The scene side lives in the Battle scene under `UiCanvas/CutsceneDialogue`: the player's boy and girl portraits (the
one matching the chosen character shows), the character's portrait with its `OldManSigh` and `OldManExclaim` children
(move these to place the effects), and `DialogueBox` with its `Text (TMP)` and `TEXDraw`. Timings, the listener's dim
colour and the effects are tuned on `CutscenePlayer`; the box's font sizes and height range on
`BattleDialogueController` (**Cutscene Box**); the old man's beep on **Cutscene Character Pitch**. All of them can be
tuned live in Play mode. A new character with different art needs its own portrait and effect objects there.

## A new act

1. Open `Data/ActResource/ActResource_ActN` (Acts 2 to 5 already exist as locked placeholders).
2. Fill in: display and area name, story and lessons (the About panel), island sprites, the **Map Picture** (one picture
   for the whole level map, 108 px wide, bottom = level 1), map banner and title colour, level map music, battle music,
   the four battle background layers and foreground, and the ambience effects for battle and map.
3. Add its levels in order, then open **Math Quest > Act Level Designer** to drag each level onto the map picture. The
   designer shows the map exactly as the game will.
4. Make the art for the act following [Art](#art) (`UI_ACT_N`, `ENEMIES_ACT_N`, `ASKERS_ACT_N`, `ENVIRONMENT_ACT_N`).
5. Unlocking is still a placeholder: **Unlocked Act Count** on `ActSelectionView` (Menu scene) sets how many acts,
   from Act 1, are open. Raise it when the act is ready.

## Enemies

1. Add the enemy's art to the act's sheets: the body to `ENEMIES_ACT_N` (128 × 128 cells) and its asker portrait to
   `ASKERS_ACT_N` (96 × 96).
2. Duplicate an enemy prefab in `Prefabs/Characters/Enemies/ActN/` (it keeps the `AnchorVFX` points and the
   `IdleMotion`), set the new sprite, and tune `IdleMotion` (float, drift, breathe, sway). Use **Preview In Editor**.
3. Duplicate a `Data/CharacterResource/CharacterResource_Enemy_ActN_<Name>`: display name, max hearts, prefab,
   asker sprite, defeat dissolve material (`Shaders/PixelDissolve_*`), model scale and offset, and **skills per
   difficulty** (several per difficulty are picked at random).
4. Optional **effect layers** make parts of the enemy glow or sway. Cut the part (eyes, gems, flames, a crown) from
   the enemy's sheet as its own sprite, add it as an `Image` child of the prefab's `Model`, placed exactly over the
   body, with raycasting off and **no Canvas of its own** (a nested canvas would draw it over or under the wrong
   things). Give it a material from `Shaders/`: `GlowPulse_*` for a pulsing glow (eyes, gems; the material sets the
   tint, strength and glint) or `WindRipple_*` for a gentle sway (flames, leaves). Duplicate a material to tune it for
   one enemy, as `GlowPulse_BrambleGems` does. Small parts can also get their own `IdleMotion` (the Gnarl's mushrooms
   breathe).
5. Try it in `Scenes/Demos/EnemyAttackTest`: **Next enemy** cycles enemies, each button plays an attack, **Dissolve
   enemy** plays the defeat.

## Attacks (skills and effects)

An attack is a `SkillResource` (animation trigger + sound + effect id) pointing at a `VfxResource` (the effect timeline).

1. Build the effect in **Math Quest > VFX Editor**: steps that spawn an effect prefab on the caster or target (at the
   Root, Center or Top anchor), travel between them, or shake the camera, each at Start, Impact or End. Effect prefabs
   live in `Prefabs/VFX/Player` or `Prefabs/VFX/Enemy/<Attack>`; recolour a copy of a Pixel Arsenal effect rather than
   editing the original.
2. New `VfxResource` assets must be in `Resources/VfxResource` (the VFX Editor creates them there).
3. Create a `SkillResource` in `Data/SkillResource`: pick the effect id, the animation trigger (`Attack_Basic`,
   `Attack_Cast`, `Attack_Summon` for the player; `Attack_Basic`, `Attack_Cast`, `Attack_JumpAndLand`, `Attack_Shake`,
   `Attack_Slam` for enemies), and an attack sound.
4. Add the skill to a character's skills, and preview it in EnemyAttackTest (**Switch side** for the player's).

The player's effects are white; recolour enemy variants per enemy (the `_V2` versions are the second-colour enemies).

## Music and sound

- Files go in `Audio/` by use: `Act<N>/Music`, `Act<N>/SFX`, `Music` (shared), `UI`, `Battle`, `Dialogue`.
  Names: `BGM_…` for music, `SFX_<GROUP>_…` for effects.
- **Act music:** set on the `ActResource` (level map and battle). **A boss theme:** set **Battle Music** on that level.
- **A new sound effect:** add its id at the **end** of the `Sfx` enum (existing numbers must not change), then give it
  a clip in `Resources/Config/AudioLibrary`, and call `AudioManager.Play(Sfx.YourSound)`.
- **An attack sound:** set it on the `SkillResource`; effects from Pixel Arsenal also carry their own sounds.
- Music loops must be seamless; the existing ones were generated as exact bar lengths.

## Art

Sprites are combined into **sheets**: one PNG per group holding only the sprites in use, each cut with its rectangle,
9-slice border and pivot. Names say what a sprite is (`UI_ICON_PAUSE`, `ENEMY_ACT1_PYRE_WISP`).

| Sheet | Contents |
|---|---|
| `Art/Sprites/UI/UI_ELEMENTS` | Shared UI: buttons, panels, ribbons, icons, hearts, stars |
| `Art/Sprites/UI/UI_TITLE`, `UI_ACT_SELECTION`, `UI_ACT_1` | Title art, act islands, Act 1 map banners and level buttons |
| `Art/Sprites/Characters/CHARACTERS_PLAYER`, `ENEMIES_ACT_1`, `ASKERS_ACT_1` | Player (and the boy and girl cutscene busts), enemies (one row per enemy, effect-layer cuts beside each), asker portraits (96 px) |
| `Art/Sprites/Characters/CHARACTERS_OLD_MAN` | The old man's cutscene faces and his sigh and exclaim |
| `Art/Sprites/Environments/ENVIRONMENT_ACT_1` | Battle background layers |
| `Art/Sprites/Maps`, `Backgrounds`, `Branding`, `UI/Standalone`, `Characters/Guide` | Single large pictures, kept as their own files |

To add a sprite: paste it into the right sheet's PNG in free space (2 px apart from its neighbours), then in the
**Sprite Editor** cut a new rectangle, name it, and set its border and pivot. Never move or rename an existing
rectangle's id: scenes point at it. For a new act, start new sheets (`UI_ACT_2`, `ENEMIES_ACT_2`, …).

Import settings for pixel art: Filter **Point**, Compression **None**, 100 pixels per unit, no mipmaps. In UI terms,
**1 art pixel = 10 UI units**.

## Story and dialogue

- The lore: the realm of Axiom; the Great Equation broke into four Crystal Seals; each act heals one. Act 1 is the
  Academy of Beginnings, overgrown into *The Overgrown Valley of Variables*.
- Enemies are **misunderstood creatures, not villains**: the player wins by understanding (naming) them. Keep taunts
  gentle and in the world's voice.
- **Lord Zero is not mentioned or hinted at** until the final act (the client's rule).
- The guide (the Magical Guide Book) is calm and kind; its name is never shown on screen.
- Every defeat line keeps a short math hint for that level's topic.

## Testing

| Tool | Where | Use |
|---|---|---|
| **DebugController** | Battle scene | Show the answer on screen, force a skill, play a test level directly |
| **EnemyAttackTest** | `Scenes/Demos` | Every attack, every enemy, dissolves |
| **TransitionShowcase** | `Scenes/Demos` | Every transition style |
| **Reset Game Data** | Settings panel in the Menu scene | Start as a new player (also replays tutorials and the intro) |
