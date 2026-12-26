# MinesweeperTweaks

A [BepInEx 5](https://github.com/BepInEx/BepInEx) plugin for [Message From Aliens](https://store.steampowered.com/app/1858720/Message_From_Aliens/) that recolors the board in the in-game "14 Minesweeper Variants" minigame to match [14 Minesweeper Variants](https://store.steampowered.com/app/1865060/14_Minesweeper_Variants/). By default it reads the colors from your local 14MV save, and you can also override them by hand.

[简体中文](README.zh-CN.md)

| Message From Aliens                                     | 14 Minesweeper Variants                       |
| ------------------------------------------------------- | --------------------------------------------- |
| ![Minesweeper board in MFA](.github/imgs/mfa-board.jpg) | ![Board in 14MV](.github/imgs/14mv-board.jpg) |

> The screenshots also have [CustomTheme](https://github.com/Agent-0808/MFA-Mod-CustomTheme) (background color), [SyntaxTint](https://github.com/Agent-0808/MFA-Mod-SyntaxTint) (part-of-speech highlighting) and [Interface Tweaks](https://github.com/sparr/messagefromaliens-mod-InterfaceTweaks) (compact and centered board layout) enabled.

wow. such identical. very exact. much same. wow.

## Features

- Recolors the bottom-right area of the board page during a round to the 14MV palette; everything else keeps the original MFA theme.
- The "correct answer" shown in the left panel after a wrong answer also uses the 14MV palette: the whole left panel gets a `BackgroundColor` backdrop, `trap` uses the flag color, `no` uses the hint color, and numbers/`space` use the foreground color; it stays styled after leaving the board page.
- After a failed answer, hidden cells on the right board follow the correct answer (mines show `trap`, safe cells show `no`); cells where your input differs from the answer (unfilled counts as `no`) are shown in `ErrorColor`; unfilled mine cells, whose error is inferred, use `ErrorColor` blended with the background color.
- Shrinks the glyphs on the board.
- Adds freehand drawing on the board page (see [Drawing](#drawing)).
- Reads `BackgroundColor`, `ForegroundColor`, `FlagColor`, `UnrevealedCellColor`, `HintColor` and `ErrorColor` from `Options` in 14MV's `minevar_v2.save` by default; changing colors in 14MV takes effect the next time you enter the board page, with no restart of MFA needed.
- Supports overriding the six colors (background, foreground, flag, unrevealed, hint, error) in `.cfg`, and scaling the board glyphs with `symbol_scale`.
- Optional [Mod Settings](https://github.com/sparr/messagefromaliens-mod-ModSettings) integration: all options can be adjusted in-game and apply immediately.
- Best paired with the minesweeper features of [Interface Tweaks](https://github.com/sparr/messagefromaliens-mod-InterfaceTweaks) (compact board, center board).
- Compatible with [CustomTheme](https://github.com/Agent-0808/MFA-Mod-CustomTheme): does not touch the global foreground/background colors or the camera background.
- Compatible with [SyntaxTint](https://github.com/Agent-0808/MFA-Mod-SyntaxTint): the board glyphs always use the 14MV palette, and syntax highlighting on other pages is unaffected.

![Correct answer after a failed answer](.github/imgs/mfa-answer.jpg)

## Drawing

![Doodling on the board](.github/imgs/mfa-paint.jpg)

Click the button at the bottom-right of the board page to enter drawing mode and draw freely over the whole bottom-right board area.

- Hold the left button to draw freehand strokes.
- Hold the right button and touch any stroke to erase it entirely.
- Scroll the mouse wheel to cycle through preset colors.
- Press `Ctrl+Z` to undo the last stroke.
- Drawing mode does not trigger the original left/right mouse button actions.
- Click the button again to leave drawing mode; strokes remain and are shown half-transparent.

## Unlock condition

After completing 1 geography test, the game announces and unlocks "14 Minesweeper Variants" in the "small game" menu. At the same time, this mod's settings appear in Mod Settings and an unlock message shows in the left panel. The mod itself is enabled by default (`enabled = true`); before unlocking, only the settings entries are hidden, and the `.cfg` can still be edited by hand.

## Color mapping

| Board element                                                         | Color source                                | Setting                         |
| --------------------------------------------------------------------- | ------------------------------------------- | ------------------------------- |
| Backdrop of the bottom-right board area (revealed cells show through) | `BackgroundColor`                           | `[colors] background`           |
| Left-panel backdrop while showing `correct answer`                    | `BackgroundColor`                           | `[colors] background`           |
| Unrevealed/flagged cell background                                    | `UnrevealedCellColor`                       | `[colors] unrevealed`           |
| Number/`space`/`no` glyphs and cell borders                           | `ForegroundColor`                           | `[colors] foreground`           |
| Border opacity                                                        | `line_alpha`                                | `[general] line_alpha`          |
| `trap` (flag) glyphs                                                  | `FlagColor`                                 | `[colors] flag`                 |
| `no` (non-mine) glyphs in the left-panel answer                       | `HintColor`                                 | `[colors] hint`                 |
| Hidden cells filled wrongly by the player on fail                     | `ErrorColor`                                | `[colors] error`                |
| Drawn `trap` glyph on unfilled mine cells after fail                  | `ErrorColor` blended with `BackgroundColor` | `[colors] error` / `background` |
| Drawn `no` glyph on unfilled safe cells after fail                    | `ForegroundColor`                           | `[colors] foreground`           |

If the save is missing, fields are missing, or parsing fails, the mod falls back to the 14MV defaults (background `#373737`, foreground `#FFFFFF`, flag `#FFBF00`, unrevealed cell `#000000`, hint `#009800`, error `#FF0000`) and logs a warning once.

## Installation

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx) (tested on 5.4.23.6).
2. Put `MinesweeperTweaks.dll` into `<game folder>/BepInEx/plugins/MinesweeperTweaks/`.
3. Launch the game; the settings entries show once the unlock condition above is met, and the 14MV palette is applied automatically when you enter the board page.

Optional: install [Mod Settings](https://github.com/sparr/messagefromaliens-mod-ModSettings) to edit all options in-game.

## Configuration

On first launch the mod generates `BepInEx/config/0808.messagefromaliens.minesweepertweaks.cfg`. After editing the file by hand, restart the game; changes made through Mod Settings apply immediately.

- `[general] enabled`: master switch, default `true`.
- `[general] answer_board`: whether to reveal the correct answer on the right board after failing, default `true`; when off, the right board keeps its normal palette without swapping glyphs, drawing unfilled cells, or marking errors.
- `[general] answer_left`: whether to apply the 14MV palette and backdrop to the correct answer page in the left panel, default `true`.
- `[general] save_path`: path to 14MV's save; leave empty to auto-detect (`%APPDATA%\Godot\app_userdata\Minesweeper Variants\minevar_v2.save`, Linux and macOS paths are also supported); once a save is detected, its path is written back to the config automatically.
- `[general] symbol_scale`: scale of the board glyphs, default `0.75`, range `0.1`–`2`; only affects board glyphs, not borders or click areas.
- `[general] line_alpha`: opacity of the 5×5 cell borders, default `1` (solid), range `0`–`1`; `0.25` is the game default.
- `[colors] background` / `foreground` / `flag` / `unrevealed` / `hint` / `error`: hex `RRGGBB`; leave empty to follow the 14MV save, or fill in to override.
  - When no readable 14MV save is found, empty color fields are filled with the 14MV defaults so they can be viewed and edited in Mod Settings; clear them to follow the save again after installing 14MV.
- `[paint] enabled`: show the paint button and enable drawing, default `true`.
- `[paint] transparency`: show strokes half-transparent after leaving drawing mode, default `true` (standalone switch; does not read the 14MV save).
- `[paint] colors`: comma-separated `RRGGBB` preset colors; leave empty to follow `PaintColorPresets` in the 14MV save (falls back to the 14MV default 9 colors).
- `[paint] stroke_width`: stroke width in board units (1 = one cell), default `0.08`, range `0.02`–`0.3`.

```ini
[general]
enabled = true
answer_board = true
answer_left = true
save_path =
symbol_scale = 0.75
line_alpha = 1

[colors]
background =
foreground =
flag =
unrevealed =
hint =
error =

[paint]
enabled = true
transparency = true
colors =
stroke_width = 0.08
```

## Related projects

- [Mod Settings](https://github.com/sparr/messagefromaliens-mod-ModSettings)
- [Interface Tweaks](https://github.com/sparr/messagefromaliens-mod-InterfaceTweaks)
- [SyntaxTint](https://github.com/Agent-0808/MFA-Mod-SyntaxTint)
- [CustomTheme](https://github.com/Agent-0808/MFA-Mod-CustomTheme)

## Building

Requires the [.NET SDK](https://dotnet.microsoft.com/download) and the game folder. Set the game path with the `-GameDir` / `-SteamLibraryDir` arguments or a local `GamePaths.props`.

```powershell
pwsh ./scripts/build.ps1
pwsh ./scripts/deploy.ps1
```
