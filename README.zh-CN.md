# MinesweeperTweaks

为 [Message From Aliens](https://store.steampowered.com/app/1858720/Message_From_Aliens/) 提供 [BepInEx 5](https://github.com/BepInEx/BepInEx) 插件，把游戏内“14 扫雷变体”小游戏的棋盘换成 [14 Minesweeper Variants](https://store.steampowered.com/app/1865060/14_Minesweeper_Variants/) 的配色，并默认读取你本地 14MV 存档里的配色，也支持手动覆盖。

[English](README.md)

| Message From Aliens                       | 14 Minesweeper Variants                   |
| ----------------------------------------- | ----------------------------------------- |
| ![MFA 中的扫雷棋盘](.github/imgs/mfa-board.jpg) | ![14MV 中的棋盘](.github/imgs/14mv-board.jpg) |

> 图里同时启用了 [CustomTheme](https://github.com/Agent-0808/MFA-Mod-CustomTheme)（背景色）、[SyntaxTint](https://github.com/Agent-0808/MFA-Mod-SyntaxTint)（词性高亮）和 [Interface Tweaks](https://github.com/sparr/messagefromaliens-mod-InterfaceTweaks)（棋盘紧凑与居中布局）

哇袄，太一样了

## 功能

- 修改对局中棋盘页的右下区域为 14MV 配色，其他部分保持 MFA 原主题。
- 答错后左侧面板显示的“正确答案”也使用 14MV 配色：左栏整块铺 `BackgroundColor` 底板，`trap` 为旗标色、`no` 为提示色、数字/`space` 为前景色；离开棋盘页后该配色仍会保留。
- 失败后右侧棋盘的隐藏格字形跟随正确答案（雷显示 `trap`、非雷显示 `no`），玩家填写与答案不一致（未填视作 `no`）时用 `ErrorColor` 标红；其中未填的雷格为推断出的错误，使用与背景色混合的 `ErrorColor`。
- 缩小棋盘中符号大小
- 支持在棋盘页自由涂鸦（详见[涂鸦](#涂鸦)）。
- 默认读取 14MV 存档 `minevar_v2.save` 的 `Options` 配色；在 14MV 里改色后重新进入棋盘页即可生效，无需重启 MFA。
- 支持用 `.cfg` 覆盖背景、前景、旗标、未翻开格、提示色、错误色六个颜色，并可用 `symbol_scale` 缩放棋盘字形。
- 可选联动 [Mod Settings](https://github.com/sparr/messagefromaliens-mod-ModSettings)，所有选项都可以在游戏内实时调整并立即生效。
- 建议配合 [Interface Tweaks](https://github.com/sparr/messagefromaliens-mod-InterfaceTweaks) 的扫雷相关功能（紧凑棋盘 `compact board`、居中棋盘 `center board`）一起使用
- 与 [CustomTheme](https://github.com/Agent-0808/MFA-Mod-CustomTheme) 兼容：不修改全局前景/背景色与相机背景。
- 与 [SyntaxTint](https://github.com/Agent-0808/MFA-Mod-SyntaxTint) 兼容：棋盘字形始终为 14MV 配色，其他页面的语法高亮不受影响。

![答错后的正确答案](.github/imgs/mfa-answer.jpg)

## 涂鸦

![棋盘上的涂鸦](.github/imgs/mfa-paint.jpg)

在棋盘页点击右下角的按钮进入涂鸦模式，可以在整个右下棋盘区域自由手绘。

- 按住左键自由画线。
- 按住右键划过任意一笔即可整笔擦除。
- 滚动鼠标滚轮在预设颜色间切换。
- 按 `Ctrl+Z` 撤销最后一笔。
- 涂鸦模式下不会触发原有鼠标左键/右键功能。
- 再次点击按钮退出涂鸦模式，笔迹保留并以半透明显示。

## 解锁条件

完成 1 道地理学测试后，游戏会在“小游戏”菜单公布并解锁“14 扫雷变体”，同时本 mod 的设置出现在 Mod Settings 中，并在左侧面板提示解锁。功能本身默认开启（`enabled = true`），解锁前只是设置项不可见，`.cfg` 仍可手动编辑。

## 颜色映射

| 棋盘元素                          | 颜色来源                                          | 配置项                             |
| ----------------------------- | --------------------------------------------- | ------------------------------- |
| 右下棋盘区域底板（已翻开格透出）              | `BackgroundColor`                             | `[colors] background`           |
| 左栏答案底板（显示 `correct answer` 时） | `BackgroundColor`                             | `[colors] background`           |
| 未翻开/标记格底色                     | `UnrevealedCellColor`                         | `[colors] unrevealed`           |
| 棋盘数字/`space`/`no` 字形与边框       | `ForegroundColor`                             | `[colors] foreground`           |
| 边框透明度                         | `line_alpha`                                  | `[general] line_alpha`          |
| `trap`（旗标）字形                  | `FlagColor`                                   | `[colors] flag`                 |
| 左栏答案中的 `no`（非雷）字形             | `HintColor`                                   | `[colors] hint`                 |
| 失败后玩家填错的隐藏格                   | `ErrorColor`                                  | `[colors] error`                |
| 失败后未填雷格补画的 `trap` 字形          | `ErrorColor` 与 `BackgroundColor` 按 40%/60% 混合 | `[colors] error` / `background` |
| 失败后未填非雷格补画的 `no` 字形           | `ForegroundColor`                             | `[colors] foreground`           |

存档缺失、字段缺失或解析失败时回退到 14MV 默认值（背景 `#373737`、前景 `#FFFFFF`、旗标 `#FFBF00`、未翻开格 `#000000`、提示色 `#009800`、错误色 `#FF0000`），仅在日志中警告一次。

## 安装

1. 安装 [BepInEx 5](https://github.com/BepInEx/BepInEx)（在 5.4.23.6 上测试）。
2. 将 `MinesweeperTweaks.dll` 放到 `<游戏目录>/BepInEx/plugins/MinesweeperTweaks/`。
3. 启动游戏，满足上述解锁条件后即可看到设置项；进入棋盘页后自动应用 14MV 配色。

可选：安装 [Mod Settings](https://github.com/sparr/messagefromaliens-mod-ModSettings) 在游戏内调整所有选项。

## 配置

首次启动后会在 `BepInEx/config/0808.messagefromaliens.minesweepertweaks.cfg` 生成配置文件。手动修改文件后需重启游戏；通过 Mod Settings 修改会立即生效。

- `[general] enabled`：总开关，默认 `true`。
- `[general] answer_board`：揭露答案（失败）时是否改变右侧题板，默认 `true`；关闭后右侧只保留正常配色，不替换字形、不补画未填格、不标错。
- `[general] answer_left`：是否给左侧“正确答案”页面应用 14MV 配色与底板，默认 `true`。
- `[general] save_path`：14MV 存档路径，留空自动探测（`%APPDATA%\Godot\app_userdata\Minesweeper Variants\minevar_v2.save`，也兼容 Linux 与 macOS 路径）；探测到存在的存档时会自动把路径写回配置文件。
- `[general] symbol_scale`：棋盘字形缩放比例，默认 `0.75`，范围 `0.1`～`2`，只影响棋盘字形，不影响边框和点击区域。
- `[general] line_alpha`：5×5 格子边框透明度，默认 `1`（实心），范围 `0`～`1`；`0.25` 为游戏原默认。
- `[colors] background` / `foreground` / `flag` / `unrevealed` / `hint` / `error`：十六进制 `RRGGBB`，留空跟随 14MV 存档，填写则覆盖。
  - 未检测到可读的 14MV 存档时，会自动把空的颜色配置填入 14MV 默认值，方便在 Mod Settings 中查看和修改；之后安装 14MV 时清空这些字段即可重新跟随存档。
- `[paint] enabled`：显示画图按钮并启用涂鸦，默认 `true`。
- `[paint] transparency`：离开涂鸦模式后笔迹是否半透明显示，默认 `true`（独立开关，不读取 14MV 存档）。
- `[paint] colors`：逗号分隔的 `RRGGBB` 预设色；留空跟随 14MV 存档的 `PaintColorPresets`（不可读时使用 14MV 默认 9 色）。
- `[paint] stroke_width`：笔画宽度（1 = 一格边长），默认 `0.08`，范围 `0.02`～`0.3`。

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

## 相关项目

- [Mod Settings](https://github.com/sparr/messagefromaliens-mod-ModSettings)
- [Interface Tweaks](https://github.com/sparr/messagefromaliens-mod-InterfaceTweaks)
- [SyntaxTint](https://github.com/Agent-0808/MFA-Mod-SyntaxTint)
- [CustomTheme](https://github.com/Agent-0808/MFA-Mod-CustomTheme)

## 构建

需要 [.NET SDK](https://dotnet.microsoft.com/download) 和游戏目录，游戏路径可通过 `-GameDir` / `-SteamLibraryDir` 参数或本地 `GamePaths.props` 指定。

```powershell
pwsh ./scripts/build.ps1
pwsh ./scripts/deploy.ps1
```
