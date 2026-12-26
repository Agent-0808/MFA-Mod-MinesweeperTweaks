using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Shapes2D;
using UnityEngine;

// ModSettings 通过程序集元数据获取 mod 名称（游戏词 ID）
[assembly: AssemblyMetadata("MessageFromAliens.Name", "2e1 detrap de variant de small modify ness")]
// ModSettings 解锁提示：赢 1 道 geography 谜题、游戏解锁小游戏页后解锁，与 InterfaceTweaks 的扫雷设置一致
[assembly: AssemblyMetadata("MessageFromAliens.Unlock", "[geography-riddle-1] 2e1 detrap de variant de modify ness")]

namespace MinesweeperTweaks
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "0808.messagefromaliens.minesweepertweaks";
        public const string Name = "MinesweeperTweaks";
        public const string Version = "0.3.0";

        internal const string BoardPage = "2e1 detrap de variant";
        // 答错后游戏在左栏显示的正确答案页标题（游戏词 ID）
        private const string SolutionTitle = "correct answer";
        private const string LabelKey = "MessageFromAliens.Label";
        private const string GateKey = "MessageFromAliens.Gate";
        private const string PageKey = "MessageFromAliens.Page";
        // 14MV 六色设置归入 ModSettings 的颜色子页面
        private const string ColorPage = "2e1 detrap de variant de color";
        // 游戏自身的门令牌：赢 1 道 geography 谜题后解锁小游戏页，未解锁时 ModSettings 不显示本 mod 的设置
        private const string Gate = "[geography-riddle-1]";
        // 页面坐标系：宽 24 列（x 从 -12 到 12），高 9 行（y 从 -6.75 到 6.75）
        private const float ScreenHalfWidth = 12f;
        private const float ScreenHalfHeight = 6.75f;
        private const float BackdropZ = 2f;
        private const float CellZ = 1.5f;

        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<bool> _answerBoard;
        private static ConfigEntry<bool> _answerLeft;
        private static ConfigEntry<string> _savePath;
        private static ConfigEntry<float> _symbolScale;
        private static ConfigEntry<float> _lineAlpha;
        private static ConfigEntry<string> _background;
        private static ConfigEntry<string> _foreground;
        private static ConfigEntry<string> _flag;
        private static ConfigEntry<string> _unrevealed;
        private static ConfigEntry<string> _hint;
        private static ConfigEntry<string> _error;
        private static ConfigEntry<bool> _paintEnabled;
        private static ConfigEntry<bool> _paintTransparency;
        private static ConfigEntry<string> _paintColors;
        private static ConfigEntry<float> _paintStrokeWidth;

        private static ManualLogSource _log;
        private static List<Color> _savePaintColors;
        // 仅在游戏 Draw.Update 执行期间为 true，用于画图模式屏蔽棋盘命中
        private static bool _inGameUpdate;
        private static Palette _savePalette = Palette.Default;
        private static Palette _palette = Palette.Default;
        private static Color? _overrideBackground;
        private static Color? _overrideForeground;
        private static Color? _overrideFlag;
        private static Color? _overrideUnrevealed;
        private static Color? _overrideHint;
        private static Color? _overrideError;
        private static string _loadedSavePath;
        private static DateTime _loadedSaveStamp;
        private static bool _saveErrorLogged;
        private static bool _fillingSavePath;
        private static bool _fillingDefaults;
        private static Shape _backdrop;
        private static Shape _solutionBackdrop;
        private static readonly List<Shape> _cellBackdrops = new List<Shape>();
        private static readonly List<SpriteRenderer> _inferredMarks = new List<SpriteRenderer>();
        private static readonly Dictionary<string, Sprite> _wordSprites = new Dictionary<string, Sprite>();
        // 棋盘中已缩放的字形及其原始 localScale，下次重绘前恢复，避免影响复用的其它页面槽位
        private static readonly Dictionary<AlienCharacter, Vector3> _scaledGlyphs = new Dictionary<AlienCharacter, Vector3>();

        private void Awake()
        {
            _log = Logger;
            BindConfig();
            Paint.Enabled = _paintEnabled.Value;
            Paint.TransparencyEnabled = _paintTransparency.Value;
            Paint.StrokeWidth = _paintStrokeWidth.Value;
            ParseOverrides();
            UpdateSave(force: true);
            new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo($"{Name} {Version} loaded");
        }

        private void LateUpdate()
        {
            try
            {
                UpdateBoardVisuals();
                UpdateSolutionBackdrop();
            }
            catch (Exception e)
            {
                _log?.LogError($"MinesweeperTweaks 棋盘背景更新失败：{e}");
            }
            try
            {
                Paint.Tick(Global.manager, NormalForeground());
            }
            catch (Exception e)
            {
                _log?.LogError($"MinesweeperTweaks 涂鸦更新失败：{e}");
            }
        }

        private void BindConfig()
        {
            _enabled = Config.Bind("general", "enabled", true, Described(
                "Apply the 14 Minesweeper Variants palette to the board area.", "detrap color"));
            _answerBoard = Config.Bind("general", "answer_board", true, Described(
                "Reveal the correct answer on the right board after failing and mark wrong cells in red.", "mark correct answer in chessboard"));
            _answerLeft = Config.Bind("general", "answer_left", true, Described(
                "Apply the 14mv palette to the correct answer page in the left panel.", "correct answer de page color"));
            _symbolScale = Config.Bind("general", "symbol_scale", 0.75f, new ConfigDescription(
                "Scale of the minesweeper board's glyphs (1 = game default).",
                new AcceptableValueRange<float>(0.1f, 2f),
                Tags("small symbol")));
            _lineAlpha = Config.Bind("general", "line_alpha", 1f, new ConfigDescription(
                "Opacity of the 5x5 board cell borders.",
                new AcceptableValueRange<float>(0f, 1f),
                Tags("outline de no transparent ness")));
            _savePath = Config.Bind("general", "save_path", "", Described(
                "Path to 14 Minesweeper Variants' minevar_v2.save. Leave empty to auto-detect.", "2e1 detrap de variant de data warehouse position"));
            _background = Config.Bind("colors", "background", "", Described(
                "Board backdrop color as RRGGBB. Leave empty to read it from the 14mv save.", "back color", ColorPage));
            _foreground = Config.Bind("colors", "foreground", "", Described(
                "Board foreground color as RRGGBB. Leave empty to read it from the 14mv save.", "word color", ColorPage));
            _flag = Config.Bind("colors", "flag", "", Described(
                "Board trap mark color as RRGGBB. Leave empty to read it from the 14mv save.", "trap color", ColorPage));
            _unrevealed = Config.Bind("colors", "unrevealed", "", Described(
                "Unrevealed cell color as RRGGBB. Leave empty to read it from the 14mv save.", "hide color", ColorPage));
            _hint = Config.Bind("colors", "hint", "", Described(
                "Non-mine (no) mark color as RRGGBB. Leave empty to read it from the 14mv save.", "safe color", ColorPage));
            _error = Config.Bind("colors", "error", "", Described(
                "Wrong mark color as RRGGBB. Leave empty to read it from the 14mv save.", "wrong color", ColorPage));
            _paintEnabled = Config.Bind("paint", "enabled", true, Described(
                "Show the paint button on the minesweeper board and allow freehand drawing.", "paint"));
            _paintTransparency = Config.Bind("paint", "transparency", true, Described(
                "Show paint strokes half-transparent after leaving paint mode.", "do transparent paint"));
            _paintColors = Config.Bind("paint", "colors", "", Described(
                "Paint preset colors as comma-separated RRGGBB. Leave empty to read PaintColorPresets from the 14mv save.", "paint color"));
            _paintStrokeWidth = Config.Bind("paint", "stroke_width", 0.08f, new ConfigDescription(
                "Width of paint strokes in board units (1 = one cell).",
                new AcceptableValueRange<float>(0.02f, 0.3f),
                Tags("paint line de width")));
            Config.SettingChanged += OnSettingChanged;
        }

        private static ConfigDescription Described(string description, string label, string page = null) =>
            new ConfigDescription(description, null, Tags(label, page));

        // ModSettings 标签：显示名 + 解锁条件（游戏解锁小游戏页后才显示该设置）+ 可选的子页面名
        private static Dictionary<string, string> Tags(string label, string page = null)
        {
            var tags = new Dictionary<string, string> { [LabelKey] = label, [GateKey] = Gate };
            if (page != null)
            {
                tags[PageKey] = page;
            }
            return tags;
        }

        private static void OnSettingChanged(object sender, SettingChangedEventArgs args)
        {
            if (_fillingDefaults)
            {
                return;
            }
            if (args.ChangedSetting == _enabled)
            {
                ApplyToCurrentPage();
                return;
            }
            if (args.ChangedSetting == _answerBoard)
            {
                Draw d = Global.manager;
                if (d != null && MV.state == "fail")
                {
                    // 重绘以还原被替换的字形与文本，再按新设置重新着色
                    d.UpdateText("a");
                }
                ApplyToCurrentPage();
                return;
            }
            if (args.ChangedSetting == _answerLeft)
            {
                Draw d = Global.manager;
                if (d != null && ShowsSolution(d))
                {
                    // 重绘左栏以还原游戏/SyntaxTint 原色，再按新设置重新着色
                    d.UpdateText("a");
                }
                ApplyToCurrentPage();
                return;
            }
            if (args.ChangedSetting == _lineAlpha)
            {
                ApplyToCurrentPage();
                return;
            }
            if (args.ChangedSetting == _symbolScale)
            {
                // 先还原旧比例，再按新值重新应用
                RestoreGlyphScales();
                ApplyToCurrentPage();
                return;
            }
            if (args.ChangedSetting == _background || args.ChangedSetting == _foreground || args.ChangedSetting == _flag
                || args.ChangedSetting == _unrevealed || args.ChangedSetting == _hint || args.ChangedSetting == _error)
            {
                ParseOverrides();
                RebuildPalette();
                ApplyToCurrentPage();
                return;
            }
            if (args.ChangedSetting == _savePath)
            {
                if (_fillingSavePath)
                {
                    return;
                }
                UpdateSave(force: true);
                ApplyToCurrentPage();
                return;
            }
            if (args.ChangedSetting == _paintEnabled)
            {
                Paint.Enabled = _paintEnabled.Value;
                Draw d = Global.manager;
                if (d != null && d.current_page == BoardPage)
                {
                    // 重绘页面以重建或移除画图按钮
                    d.UpdateText("a");
                }
                return;
            }
            if (args.ChangedSetting == _paintTransparency)
            {
                Paint.TransparencyEnabled = _paintTransparency.Value;
                return;
            }
            if (args.ChangedSetting == _paintColors)
            {
                RebuildPaintColors();
                return;
            }
            if (args.ChangedSetting == _paintStrokeWidth)
            {
                Paint.StrokeWidth = _paintStrokeWidth.Value;
            }
        }

        private static void ParseOverrides()
        {
            _overrideBackground = ParseOverride(_background.Value, "colors.background");
            _overrideForeground = ParseOverride(_foreground.Value, "colors.foreground");
            _overrideFlag = ParseOverride(_flag.Value, "colors.flag");
            _overrideUnrevealed = ParseOverride(_unrevealed.Value, "colors.unrevealed");
            _overrideHint = ParseOverride(_hint.Value, "colors.hint");
            _overrideError = ParseOverride(_error.Value, "colors.error");
        }

        private static Color? ParseOverride(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }
            if (PaletteLoader.TryParseHex(value, out Color color))
            {
                return color;
            }
            _log?.LogWarning($"{name}: 无法解析颜色 '{value}'，改为跟随 14MV 存档");
            return null;
        }

        // 存档文件变化（或路径变化）时重读；首次调用用 force 强制读取
        private static void UpdateSave(bool force)
        {
            string configured = _savePath.Value;
            string path = PaletteLoader.ResolveSavePath(configured);
            // 未指定路径且探测到存在的存档时，把探测结果写回配置文件，方便玩家查看或修改
            if (string.IsNullOrWhiteSpace(configured) && File.Exists(path))
            {
                _fillingSavePath = true;
                try
                {
                    _savePath.Value = path;
                }
                finally
                {
                    _fillingSavePath = false;
                }
            }
            DateTime stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            if (!force && path == _loadedSavePath && stamp == _loadedSaveStamp)
            {
                return;
            }
            _loadedSavePath = path;
            _loadedSaveStamp = stamp;
            if (PaletteLoader.TryLoadSave(path, out Palette save, out string error))
            {
                _savePalette = save;
                _savePaintColors = PaletteLoader.LoadPaintColors(path);
                _saveErrorLogged = false;
            }
            else
            {
                _savePalette = Palette.Default;
                _savePaintColors = null;
                // 没有 14MV 存档时把默认色写入空的颜色配置，方便在 ModSettings 中查看和修改
                FillDefaultColors();
                if (!_saveErrorLogged)
                {
                    _log?.LogWarning($"{error}；使用 14MV 默认配色");
                    _saveErrorLogged = true;
                }
            }
            RebuildPalette();
            RebuildPaintColors();
        }

        private static void FillDefaultColors()
        {
            _fillingDefaults = true;
            try
            {
                FillDefaultColor(_background, Palette.Default.Background);
                FillDefaultColor(_foreground, Palette.Default.Foreground);
                FillDefaultColor(_flag, Palette.Default.Flag);
                FillDefaultColor(_unrevealed, Palette.Default.Unrevealed);
                FillDefaultColor(_hint, Palette.Default.Hint);
                FillDefaultColor(_error, Palette.Default.Error);
            }
            finally
            {
                _fillingDefaults = false;
            }
            ParseOverrides();
        }

        private static void FillDefaultColor(ConfigEntry<string> entry, Color color)
        {
            if (string.IsNullOrWhiteSpace(entry.Value))
            {
                entry.Value = ColorUtility.ToHtmlStringRGB(color);
            }
        }

        private static void RebuildPalette()
        {
            _palette = new Palette
            {
                Background = _overrideBackground ?? _savePalette.Background,
                Foreground = _overrideForeground ?? _savePalette.Foreground,
                Flag = _overrideFlag ?? _savePalette.Flag,
                Unrevealed = _overrideUnrevealed ?? _savePalette.Unrevealed,
                Hint = _overrideHint ?? _savePalette.Hint,
                Error = _overrideError ?? _savePalette.Error,
            };
        }

        // 画图预设色优先级：配置覆盖 > 14MV 存档 PaintColorPresets > 内置 14MV 默认 9 色
        private static void RebuildPaintColors()
        {
            List<Color> colors = ParsePaintColors(_paintColors.Value);
            if (colors == null || colors.Count == 0)
            {
                colors = _savePaintColors != null && _savePaintColors.Count > 0
                    ? new List<Color>(_savePaintColors)
                    : new List<Color>(PaletteLoader.DefaultPaintColors);
            }
            Paint.Colors = colors;
        }

        private static List<Color> ParsePaintColors(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }
            List<Color> colors = new List<Color>();
            foreach (string part in value.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (PaletteLoader.TryParseHex(part, out Color color))
                {
                    colors.Add(color);
                }
                else
                {
                    _log?.LogWarning($"paint.colors: 无法解析颜色 '{part}'，已忽略");
                }
            }
            return colors;
        }

        private static Color NormalForeground() =>
            _enabled.Value ? _palette.Foreground : Global.FrontColor();

        private static void ApplyToCurrentPage()
        {
            Draw d = Global.manager;
            if (d == null)
            {
                return;
            }
            try
            {
                if (_enabled.Value)
                {
                    if (d.current_page == BoardPage && MV.current_variant != "")
                    {
                        RecolorBoard(d);
                    }
                    RecolorSolution(d);
                }
                else if (d.current_page == BoardPage || ShowsSolution(d))
                {
                    // 关闭总开关后重绘棋盘与左栏，恢复游戏原色
                    d.UpdateText("a");
                }
                UpdateBoardVisuals();
                UpdateSolutionBackdrop();
            }
            catch (Exception e)
            {
                _log?.LogError($"MinesweeperTweaks 刷新失败：{e}");
            }
        }

        private static void OnPageDrawn(Draw d)
        {
            try
            {
                if (d.current_page == BoardPage)
                {
                    UpdateSave(force: false);
                }
                if (_enabled != null && _enabled.Value)
                {
                    if (d.current_page == BoardPage)
                    {
                        // 变体选择界面没有棋盘，不做任何改色
                        if (MV.current_variant != "")
                        {
                            RecolorBoard(d);
                        }
                    }
                    // 左栏显示正确答案时（包括离开棋盘页后）都保持 14MV 配色
                    RecolorSolution(d);
                }
                // 画图按钮独立于配色总开关
                Paint.OnBoardDrawn(d, NormalForeground());
            }
            catch (Exception e)
            {
                _log?.LogError($"MinesweeperTweaks 绘制失败：{e}");
            }
        }

        private static void RecolorBoard(Draw d)
        {
            List<AlienCharacter> glyphs = d.alien_right_text_down;
            if (glyphs != null)
            {
                bool failed = MV.state == "fail" && _answerBoard.Value;
                foreach (AlienCharacter ac in glyphs)
                {
                    if (ac == null || ac.sp == null || !ac.gameObject.activeInHierarchy)
                    {
                        continue;
                    }
                    if (failed && TryGetCell(ac, out int cell) && IsHiddenCell(cell))
                    {
                        RecolorFailedCell(ac, cell);
                        continue;
                    }
                    ac.sp.color = MarkColor(ac, solution: false);
                }
            }
            ApplyGlyphScale(glyphs);
            if (d.selected == null)
            {
                return;
            }
            // 棋盘页对局中 Draw.selected 只包含 5×5 格子的边框（5 个顶点的 LineRenderer）
            Color frame = _palette.Foreground;
            frame.a = _lineAlpha.Value * _palette.Foreground.a;
            foreach (LineRenderer line in d.selected)
            {
                if (line == null || line.positionCount != 5)
                {
                    continue;
                }
                line.startColor = frame;
                line.endColor = frame;
            }
        }

        // 失败后右侧棋盘的隐藏格跟随正确答案显示字形（雷 trap、非雷 no）；
        // 玩家填写与答案不一致（未填视作 no）时用纯错误色标红
        private static void RecolorFailedCell(AlienCharacter ac, int cell)
        {
            bool isMine = MV.isMine2 != null && cell < MV.isMine2.Length && MV.isMine2[cell];
            string answer = isMine ? "trap" : "no";
            if (ac.alien_txt != answer)
            {
                Sprite sprite = GetWordSprite(answer);
                if (sprite != null)
                {
                    if (ac.sp.sprite != sprite)
                    {
                        ac.sp.sprite = sprite;
                    }
                    // 同步字形文本，避免下方翻译仍显示玩家原来的标记
                    ac.alien_txt = answer;
                    ac.UpdateEarthText();
                }
            }
            int mark = MV.isMine != null && cell < MV.isMine.Length ? MV.isMine[cell] : 0;
            bool wrong = (mark == 2) != isMine;
            ac.sp.color = wrong ? _palette.Error : (isMine ? _palette.Flag : _palette.Foreground);
        }

        private static bool TryGetCell(AlienCharacter ac, out int cell)
        {
            cell = ac.line * 5 + ac.line_x;
            return ac.line >= 0 && ac.line < 5 && ac.line_x >= 0 && ac.line_x < 5;
        }

        private static bool IsHiddenCell(int cell)
        {
            return MV.current_board != null && cell >= 0 && cell < MV.current_board.Length
                && MV.current_board[cell] <= -2;
        }

        private static Sprite GetWordSprite(string word)
        {
            if (_wordSprites.TryGetValue(word, out Sprite sprite) && sprite != null)
            {
                return sprite;
            }
            sprite = Resources.Load<Sprite>("Shapes2D Sprites/" + word);
            _wordSprites[word] = sprite;
            return sprite;
        }

        // 棋盘与左栏答案的字形颜色：trap 用旗标色、数字/space 用前景色；
        // 左栏答案的 no 用提示色以便与数字区分，右侧棋盘的 no 保持前景色
        private static Color MarkColor(AlienCharacter ac, bool solution)
        {
            string text = ac.alien_txt;
            if (text == "trap")
            {
                return _palette.Flag;
            }
            return solution && text == "no" ? _palette.Hint : _palette.Foreground;
        }

        // 答错后左栏显示的“正确答案”也使用 14MV 配色，覆盖 SyntaxTint 的词性染色
        private static void RecolorSolution(Draw d)
        {
            if (!_answerLeft.Value || !ShowsSolution(d) || d.alien_left_text == null)
            {
                return;
            }
            foreach (AlienCharacter ac in d.alien_left_text)
            {
                if (ac == null || ac.sp == null || !ac.gameObject.activeInHierarchy)
                {
                    continue;
                }
                ac.sp.color = MarkColor(ac, solution: true);
            }
        }

        // 左栏当前页是正确答案：历史记录与当前标题都为 correct answer（与 InterfaceTweaks 的判断一致）
        private static bool ShowsSolution(Draw d)
        {
            if (d.currenttext < 0 || d.text_history == null || d.currenttext >= d.text_history.Count
                || !d.text_history[d.currenttext].StartsWith(SolutionTitle + "&", StringComparison.Ordinal)
                || d.alien_left_title == null)
            {
                return false;
            }
            string title = "";
            foreach (AlienCharacter ac in d.alien_left_title)
            {
                if (ac == null || !ac.gameObject.activeInHierarchy || ac.sector != "lefttitle")
                {
                    continue;
                }
                title = title == "" ? ac.alien_txt : title + " " + ac.alien_txt;
            }
            return title == SolutionTitle;
        }

        // 仅缩小棋盘字形本身（sp），不影响边框、点击区域和翻译文字
        private static void ApplyGlyphScale(List<AlienCharacter> glyphs)
        {
            if (glyphs == null)
            {
                return;
            }
            float scale = _symbolScale.Value;
            foreach (AlienCharacter ac in glyphs)
            {
                if (ac == null || ac.sp == null)
                {
                    continue;
                }
                Transform spTransform = ac.sp.transform;
                if (!_scaledGlyphs.TryGetValue(ac, out Vector3 original))
                {
                    original = spTransform.localScale;
                    _scaledGlyphs[ac] = original;
                }
                spTransform.localScale = original * scale;
            }
        }

        private static void RestoreGlyphScales()
        {
            foreach (KeyValuePair<AlienCharacter, Vector3> kv in _scaledGlyphs)
            {
                if (kv.Key != null && kv.Key.sp != null)
                {
                    kv.Key.sp.transform.localScale = kv.Value;
                }
            }
            _scaledGlyphs.Clear();
        }

        private struct CellFrame
        {
            public Vector2 Center;
            public Vector2 Size;
        }

        // 棋盘页右下区域（水平分隔线以下、竖直分隔线右侧）整体铺 14MV 背景色，上方文字说明区保持游戏原主题
        private static void UpdateBoardVisuals()
        {
            Draw d = Global.manager;
            if (d == null || !_enabled.Value || d.current_page != BoardPage || MV.current_variant == "")
            {
                HideBoardVisuals();
                return;
            }
            float top = ScreenHalfHeight - 1.5f * (d.right_text_up_line + 1);
            Vector2 panelCenter = new Vector2(ScreenHalfWidth * 0.5f, (top - ScreenHalfHeight) * 0.5f);
            Vector2 panelSize = new Vector2(ScreenHalfWidth, top + ScreenHalfHeight);
            if (_backdrop == null)
            {
                _backdrop = CreateShape(d, "MinesweeperTweaks Backdrop");
            }
            ApplyShape(_backdrop, panelCenter, panelSize, BackdropZ, _palette.Background);
            UpdateCellBackdrops(d);
        }

        // 只要左栏显示正确答案（不论当前在哪一页），就给左栏整块区域铺 14MV 背景色
        private static void UpdateSolutionBackdrop()
        {
            Draw d = Global.manager;
            if (d == null || !_enabled.Value || !_answerLeft.Value || !ShowsSolution(d))
            {
                if (_solutionBackdrop != null && _solutionBackdrop.gameObject.activeSelf)
                {
                    _solutionBackdrop.gameObject.SetActive(false);
                }
                return;
            }
            if (_solutionBackdrop == null)
            {
                _solutionBackdrop = CreateShape(d, "MinesweeperTweaks Solution Backdrop");
            }
            ApplyShape(_solutionBackdrop, new Vector2(-ScreenHalfWidth * 0.5f, 0f), new Vector2(ScreenHalfWidth, ScreenHalfHeight * 2f), BackdropZ, _palette.Background);
        }

        // 未翻开/标记的格子（current_board <= -2）使用 14MV 的未翻开格底色
        private static void UpdateCellBackdrops(Draw d)
        {
            List<CellFrame> frames = CollectCellFrames(d);
            int used = 0;
            int marksUsed = 0;
            bool failed = MV.state == "fail" && _answerBoard.Value;
            Vector3 glyphScale = BoardGlyphScale(d);
            if (frames.Count == 25 && MV.current_board != null && MV.current_board.Length == 25)
            {
                int[] cols = RankCells(frames, f => f.Center.x, true);
                int[] rows = RankCells(frames, f => f.Center.y, false);
                for (int i = 0; i < frames.Count; i++)
                {
                    int row = rows[i];
                    int col = cols[i];
                    if (row < 0 || row >= 5 || col < 0 || col >= 5)
                    {
                        continue;
                    }
                    int cell = row * 5 + col;
                    if (MV.current_board[cell] <= -2)
                    {
                        Shape shape = GetCellShape(d, used);
                        if (shape != null)
                        {
                            used++;
                            ApplyShape(shape, frames[i].Center, frames[i].Size, CellZ, _palette.Unrevealed);
                        }
                        // 失败时未填的格子视作 no：在空格上补画正确答案字形，非雷格为 no（前景色），雷格为 trap（混合后的错误色）
                        if (failed && MV.isMine != null && MV.isMine2 != null
                            && cell < MV.isMine.Length && cell < MV.isMine2.Length
                            && MV.isMine[cell] == 0)
                        {
                            SpriteRenderer mark = GetInferredMark(marksUsed);
                            if (mark != null)
                            {
                                marksUsed++;
                                ApplyInferredMark(mark, frames[i].Center, glyphScale, MV.isMine2[cell]);
                            }
                        }
                    }
                }
            }
            for (int i = used; i < _cellBackdrops.Count; i++)
            {
                Shape shape = _cellBackdrops[i];
                if (shape != null && shape.gameObject.activeSelf)
                {
                    shape.gameObject.SetActive(false);
                }
            }
            for (int i = marksUsed; i < _inferredMarks.Count; i++)
            {
                SpriteRenderer mark = _inferredMarks[i];
                if (mark != null && mark.gameObject.activeSelf)
                {
                    mark.gameObject.SetActive(false);
                }
            }
        }

        // 与棋盘字形保持同样大小：直接取当前已应用 symbol_scale 的字形缩放
        private static Vector3 BoardGlyphScale(Draw d)
        {
            if (d.alien_right_text_down != null)
            {
                foreach (AlienCharacter ac in d.alien_right_text_down)
                {
                    if (ac != null && ac.sp != null && ac.gameObject.activeInHierarchy)
                    {
                        return ac.sp.transform.localScale;
                    }
                }
            }
            return Vector3.one * _symbolScale.Value;
        }

        private static SpriteRenderer GetInferredMark(int index)
        {
            while (_inferredMarks.Count <= index)
            {
                GameObject go = new GameObject($"MinesweeperTweaks Inferred {_inferredMarks.Count}");
                _inferredMarks.Add(go.AddComponent<SpriteRenderer>());
            }
            SpriteRenderer mark = _inferredMarks[index];
            if (mark == null)
            {
                GameObject go = new GameObject($"MinesweeperTweaks Inferred {index}");
                mark = go.AddComponent<SpriteRenderer>();
                _inferredMarks[index] = mark;
            }
            return mark;
        }

        private static void ApplyInferredMark(SpriteRenderer mark, Vector2 center, Vector3 scale, bool isMine)
        {
            Sprite sprite = GetWordSprite(isMine ? "trap" : "no");
            if (mark == null || sprite == null)
            {
                return;
            }
            if (!mark.gameObject.activeSelf)
            {
                mark.gameObject.SetActive(true);
            }
            if (mark.sprite != sprite)
            {
                mark.sprite = sprite;
            }
            Transform t = mark.transform;
            Vector3 position = new Vector3(center.x, center.y, 0f);
            if (t.position != position)
            {
                t.position = position;
            }
            if (t.localScale != scale)
            {
                t.localScale = scale;
            }
            // 未填视作 no：雷格为错误的 no，显示正确答案 trap 并标红；非雷格为正确的 no
            Color color = isMine ? BlendWithBackground(_palette.Error) : _palette.Foreground;
            if (mark.color != color)
            {
                mark.color = color;
            }
        }

        // 与背景色混合，沿用游戏 DefaultColor(3) 的混色比例（40% 前景 + 60% 背景），避免纯红过于刺眼
        private static Color BlendWithBackground(Color color)
        {
            Color bg = _palette.Background;
            return new Color(
                (color.r + bg.r * 1.5f) / 2.5f,
                (color.g + bg.g * 1.5f) / 2.5f,
                (color.b + bg.b * 1.5f) / 2.5f,
                color.a);
        }

        // 取 25 个格子边框的实际位置和大小，兼容 InterfaceTweaks 的紧凑/居中布局调整
        private static List<CellFrame> CollectCellFrames(Draw d)
        {
            List<CellFrame> frames = new List<CellFrame>();
            if (d.selected == null)
            {
                return frames;
            }
            foreach (LineRenderer line in d.selected)
            {
                if (line == null || line.positionCount != 5)
                {
                    continue;
                }
                Vector2 p = line.GetPosition(0);
                Vector2 min = p;
                Vector2 max = p;
                for (int i = 1; i < 5; i++)
                {
                    p = line.GetPosition(i);
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                frames.Add(new CellFrame { Center = (min + max) * 0.5f, Size = max - min });
            }
            return frames;
        }

        // 按坐标排序得到每个格子边框所在的列/行（从 0 起）
        private static int[] RankCells(List<CellFrame> frames, Func<CellFrame, float> selector, bool ascending)
        {
            int[] order = new int[frames.Count];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }
            Array.Sort(order, (a, b) =>
            {
                float va = selector(frames[a]);
                float vb = selector(frames[b]);
                return ascending ? va.CompareTo(vb) : vb.CompareTo(va);
            });
            int[] ranks = new int[frames.Count];
            int rank = -1;
            float prev = 0f;
            bool first = true;
            foreach (int index in order)
            {
                float value = selector(frames[index]);
                if (first || Mathf.Abs(value - prev) > 0.01f)
                {
                    rank++;
                    prev = value;
                    first = false;
                }
                ranks[index] = rank;
            }
            return ranks;
        }

        private static Shape GetCellShape(Draw d, int index)
        {
            while (_cellBackdrops.Count <= index)
            {
                Shape shape = CreateShape(d, $"MinesweeperTweaks Cell {_cellBackdrops.Count}");
                if (shape == null)
                {
                    return null;
                }
                _cellBackdrops.Add(shape);
            }
            return _cellBackdrops[index];
        }

        // 沿用游戏自身的 Shapes2D 矩形填充，z 越大越靠后（字形与边框在 z=0）
        private static Shape CreateShape(Draw d, string objectName)
        {
            Shape shape = d.DrawRect(1f, 1f, new Vector3(0f, 0f, BackdropZ), 0, fill: true);
            if (shape == null)
            {
                return null;
            }
            shape.gameObject.name = objectName;
            shape.gameObject.SetActive(false);
            return shape;
        }

        private static void ApplyShape(Shape shape, Vector2 center, Vector2 size, float z, Color color)
        {
            if (shape == null)
            {
                return;
            }
            bool wasActive = shape.gameObject.activeSelf;
            if (!wasActive)
            {
                shape.gameObject.SetActive(true);
            }
            bool changed = !wasActive;
            Transform t = shape.transform;
            Vector3 position = new Vector3(center.x, center.y, z);
            if (t.position != position)
            {
                t.position = position;
            }
            Vector3 scale = new Vector3(size.x, size.y, 1f);
            if (t.localScale != scale)
            {
                t.localScale = scale;
                changed = true;
            }
            // Shapes2D 的材质颜色直接按线性值处理，需把 sRGB 调色板转换后再写入
            Color shapeColor = Palette.ToUnity(color);
            if (shape.settings.outlineColor != shapeColor)
            {
                shape.settings.outlineColor = shapeColor;
                changed = true;
            }
            if (changed)
            {
                shape.ComputeAndApply();
            }
        }

        private static void HideBoardVisuals()
        {
            if (_backdrop != null && _backdrop.gameObject.activeSelf)
            {
                _backdrop.gameObject.SetActive(false);
            }
            foreach (Shape shape in _cellBackdrops)
            {
                if (shape != null && shape.gameObject.activeSelf)
                {
                    shape.gameObject.SetActive(false);
                }
            }
            foreach (SpriteRenderer mark in _inferredMarks)
            {
                if (mark != null && mark.gameObject.activeSelf)
                {
                    mark.gameObject.SetActive(false);
                }
            }
        }

        // 新题或切换变体（MV.NewBoard）时清空涂鸦并退出画图模式
        [HarmonyPatch(typeof(MV), nameof(MV.NewBoard))]
        private static class MVNewBoardPatch
        {
            private static void Postfix()
            {
                Paint.Reset();
            }
        }

        // 标记游戏自身的 Draw.Update 执行区间：只有在区间内才屏蔽棋盘指针命中
        [HarmonyPatch(typeof(Draw), "Update")]
        private static class DrawUpdatePatch
        {
            [HarmonyPrefix]
            [HarmonyPriority(Priority.Last)]
            private static void Prefix()
            {
                _inGameUpdate = true;
            }

            [HarmonyPostfix]
            [HarmonyPriority(Priority.First)]
            private static void Postfix()
            {
                _inGameUpdate = false;
            }

            [HarmonyFinalizer]
            private static void Finalizer()
            {
                _inGameUpdate = false;
            }
        }

        // 画图模式下让游戏 Update 的棋盘命中判定拿到棋盘外坐标，避免触发扫雷标记；
        // 涂鸦自身在 LateUpdate 中直接转换真实鼠标坐标，不受此补丁影响
        [HarmonyPatch(typeof(Camera), nameof(Camera.ScreenToWorldPoint), typeof(Vector3))]
        private static class ScreenToWorldPointPatch
        {
            private static void Postfix(ref Vector3 __result)
            {
                if (!_inGameUpdate)
                {
                    return;
                }
                try
                {
                    if (Paint.BlocksBoardPointer())
                    {
                        __result = new Vector3(-1000f, -1000f, 0f);
                    }
                }
                catch (Exception e)
                {
                    _log?.LogError($"MinesweeperTweaks 画图模式屏蔽指针失败：{e}");
                }
            }
        }

        // 画图模式下右键仅用于擦除：让游戏 Update 的物理射线落空，屏蔽右键查询词义及其它命中
        [HarmonyPatch(typeof(Camera), nameof(Camera.ScreenPointToRay), typeof(Vector3))]
        private static class ScreenPointToRayPatch
        {
            private static void Postfix(ref Ray __result)
            {
                if (!_inGameUpdate)
                {
                    return;
                }
                try
                {
                    if (Paint.BlocksWordLookup())
                    {
                        __result = new Ray(new Vector3(0f, 0f, -100f), Vector3.back);
                    }
                }
                catch (Exception e)
                {
                    _log?.LogError($"MinesweeperTweaks 画图模式屏蔽右键查询失败：{e}");
                }
            }
        }

        [HarmonyPatch(typeof(HardwareCursor), nameof(HardwareCursor.Apply))]
        private static class HardwareCursorApplyPatch
        {
            private static void Prefix(ref Color c)
            {
                try
                {
                    if (Paint.TryGetCursorColor(ref c))
                    {
                        return;
                    }
                    // 非画图模式悬停在画图按钮上时使用游戏的可点击光标色
                    if (Paint.HoverButton())
                    {
                        Draw d = Global.manager;
                        if (d != null && c == d.DefaultColor(5))
                        {
                            c = d.DefaultColor(0);
                        }
                    }
                }
                catch (Exception e)
                {
                    _log?.LogError($"MinesweeperTweaks 涂鸦光标失败：{e}");
                }
            }
        }

        [HarmonyPatch(typeof(Draw), nameof(Draw.UpdateText1))]
        private static class UpdateText1Patch
        {
            private static void Prefix()
            {
                // 槽位是跨页面复用的，重绘前先还原上次缩放过的字形
                RestoreGlyphScales();
            }

            private static void Postfix(Draw __instance)
            {
                OnPageDrawn(__instance);
            }
        }
    }
}
