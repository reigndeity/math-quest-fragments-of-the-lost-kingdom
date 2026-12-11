# Sprite reorganization

Done on the `refactor-and-organize` branch: the 23 unused sprites are deleted, the other 74 moved and renamed into
`Art/Sprites`, and the atlases are in `Art/Atlases`.

## What the audit found

- **97 images** in `Imported Assets/FWE Sprites` (including its `TEMPORARY` folder). `Art/Sprites` is empty.
- **74 are used** by a scene, prefab, resource, animation or Player Settings.
- **23 are not used anywhere** (checked against every scene, prefab, asset, animation, material, the code and
  Player Settings).
- **No exact duplicates.** The look-alikes (old map, old title, second Foxwhale logo, other timer, extra triangles and
  so on) are all in the unused list below.
- `Math quest logo.png` is only used by **Player Settings** (the app icon or splash), so it stays.

## How the atlases work (recommended)

Use Unity **Sprite Atlas** assets (`.spriteatlas`), one per group below. Each atlas is a list of folders; when the game is
built, Unity packs every sprite in those folders into **one big texture**, so the game gets exactly what a hand-made
sheet gives (one texture, fewer draw calls, less memory).

Why this instead of pasting everything into one big PNG by hand:

- **Nothing breaks.** Every scene, prefab and resource points at sprites by an ID that stays the same when a file is
  moved or renamed inside Unity. Merging PNGs by hand gives every sprite a new ID, and each of the ~74 sprites' uses
  would have to be repointed across the scenes and prefabs (9-slice borders included).
- **The art stays easy to edit.** Each sprite is still its own file (or small sheet); redraw one and the atlas
  repacks it.
- It is the standard Unity way, and it is what a "1 big sprite atlas" gives at runtime.

Atlas settings for pixel art: Filter **Point**, Compression **None**, Padding **4**, **Allow Rotation off** and **Tight
Packing off** (both break UI images), Max size 2048.

Big one-off pictures (the 1024 px math pattern, the 800 px logo, full-screen art) stay **out of atlases**: packing them
would waste most of an atlas page.

## Proposed layout

Everything moves from `Imported Assets/FWE Sprites` to `Art/Sprites`. Names become UPPER_SNAKE_CASE, starting with what
they are.

| Folder | Atlas | What goes in | Sizes |
|---|---|---|---|
| `Art/Sprites/UI/Elements` | **UI_ELEMENTS** | shared UI: button sheets, banners, frames, icons, hearts, stars, timer, lock, triangles, circles, rounded squares, dialogue bubble, tutorial hand and ripple, shadow, white square, transition circle | flexible (UI) |
| `Art/Sprites/UI/Title` | **UI_TITLE** | title art, title pieces | 256 |
| `Art/Sprites/UI/ActSelection` | **UI_ACT_SELECTION** | the five act islands | 256 |
| `Art/Sprites/UI/Act1` | **UI_ACT_1** | act title banner, level banner and buttons, level outline | flexible (UI) |
| `Art/Sprites/UI/Standalone` | none | `UI_TRANSITION_CIRCLE` (512), `UI_WHITE_SQUARE` (500): big, and stretched as whole textures | |
| `Art/Sprites/Characters/Player` | **CHARACTERS_PLAYER** | boy and girl, front (128) and back (256) | 128 and 256 |
| `Art/Sprites/Characters/Guide` | **CHARACTERS_GUIDE** | the guide book | 128 |
| `Art/Sprites/Characters/Enemies/Act1` | **ENEMIES_ACT_1** | the Act 1 enemies | 128 |
| `Art/Sprites/Characters/Askers/Act1` | **ASKERS_ACT_1** | the Act 1 asker portraits and their circle frame | 96 |
| `Art/Sprites/Environments/Act1` | **ENVIRONMENT_ACT_1** | the battle background layers and foreground | 108 × 192 |
| `Art/Sprites/Maps` | none | `MAP_ACT_1` (108 × 456, one per act) | |
| `Art/Sprites/Backgrounds` | none | `BG_MATH_PATTERN` (1024) | |
| `Art/Sprites/Branding` | none | `LOGO_FOXWHALE_WHITE` (800), `LOGO_MATH_QUEST` (Player Settings) | |

### Renames (examples, full list applied in the move)

| Now | New |
|---|---|
| `Act1_Enemies/wisp.png` | `ENEMY_ACT1_WISP.png` |
| `Act1_Enemies/evil_wisp.png` | `ENEMY_ACT1_WISP_V2.png` (matches the prefab names) |
| `Act1_Enemies/null1.png`, `NULL_1_WIND.png` | `ENEMY_ACT1_NULL1.png`, `ENEMY_ACT1_NULL1_WIND.png` |
| `Act1_Asker/e_wisp.png`, `e_e_wisp.png` | `ASKER_ACT1_WISP.png`, `ASKER_ACT1_WISP_V2.png` |
| `MALE_BACK_FULL.png`, `MALE_FRONT.png` | `PLAYER_BOY_BACK.png`, `PLAYER_BOY_FRONT.png` |
| `BOOK_1.png` | `GUIDE_BOOK.png` |
| `Act_1_Island.png`, `act_2_locked_island.png` | `ISLAND_ACT1.png`, `ISLAND_ACT2_LOCKED.png` |
| `BG-1.png` … `Foreground.png`, `ground.png` | `ENV_ACT1_BG_1.png` … `ENV_ACT1_FOREGROUND.png`, `ENV_ACT1_GROUND.png` |
| `sprite_sheet_1.png` (icons) | `UI_ICONS.png` |
| `sprite_sheet_2.png` (banners, holders, dialogue) | `UI_PANELS.png` |
| `TEMPORARY/heart_fill_16px.png` | `UI_HEART_FILL.png` |
| `ACT_1_MAP_LEVEL.png` | `MAP_ACT_1.png` |

Moves and renames are done with each file's `.meta`, so every reference keeps working.

## Unused sprites to delete (23)

`ALGEBRA.png`, `BOOK_2.png`, `BOOK_2_TALKING.png`, `FoxwhaleLogo.png` (the white one is used), `Pattern.png`,
`Splash_MathPatternBG.png`, `TITLE.png` (`TITLE_NOTEXT` is used), `map_select.png` (old level map), `tutorial_dot.png`,
and from `TEMPORARY`: `book_guide_front_color_64px`, `book_guide_noface_front_color_64px`, `boy_back_3q_v3_64px`,
`girl_back_3q_64px`, `golem_front_color_64px`, `dialogue_box_shaded_32px`, `lock_locked_outline_32px`,
`star_outline_16px`, `timer_32px`, and the six unused triangles (`triangle_left/right_pointing` and their outlines,
`triangle_outline_16x16`).

They are recoverable from git history after deleting.

## Order of work

1. You commit what you have now (git shows moves already in progress, like `Imported Assets/TEMPORARY` and the intro
   video).
2. Delete the 23 unused sprites.
3. Move and rename the rest into `Art/Sprites` (with their `.meta` files).
4. Create the atlases and set them to the pixel-art settings.
5. Check: no missing sprites in any scene or prefab, and a quick play through the menu and a battle.
