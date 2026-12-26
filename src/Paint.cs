using System;
using System.Collections.Generic;
using UnityEngine;

namespace MinesweeperTweaks
{
    // 扫雷棋盘页的涂鸦：左键自由画线、右键整笔擦除、滚轮切换预设颜色、Ctrl+Z 撤销上一笔。
    // 只在当前棋盘有效，新题、换变体或离开棋盘页时立即清空，不写入存档或配置。
    internal static class Paint
    {
        internal const string ButtonSector = "minesweepertweaks.paint";
        // InterfaceTweaks 的扫雷设置按钮所在 sector，点击它们时不应落笔
        private const string ToggleSector = "interfacetweaks.toggle";
        private const string ButtonWord = "paint";
        // 涂鸦画在字形与边框（z=0）前方，底板在 z>0
        private const float StrokeZ = -1f;
        // 相邻采样点的最小世界距离，控制折线顶点数
        private const float MinPointDistance = 0.03f;
        // 橡皮命中距离在画笔半宽之外额外增加的容差
        private const float EraserMargin = 0.12f;
        // 离开画图模式后笔迹的透明度：14MV 以 sRGB 空间 0.5 混合，MFA 在 Linear 空间混合，
        // 取 0.3 使屏幕上的混合结果接近 14MV 的观感
        private const float InactiveAlpha = 0.3f;
        // 与棋盘底板一致的右下区域范围
        private const float ScreenHalfWidth = 12f;
        private const float ScreenHalfHeight = 6.75f;
        private const float LineHeight = 1.5f;
        // 按钮字形位置：右侧面板第一行最右列（alien_slots[23, 4]）
        private const int ButtonColumn = 24;
        private const int ButtonRow = 4;

        private sealed class Stroke
        {
            internal readonly List<Vector2> Points = new List<Vector2>();
            internal LineRenderer Renderer;
            internal Color BaseColor;
        }

        private static readonly List<Stroke> _strokes = new List<Stroke>();
        private static readonly List<AlienCharacter> _buttonGlyphs = new List<AlienCharacter>();
        private static Stroke _activeStroke;
        private static bool _active;
        private static int _colorIndex;
        private static float _appliedAlpha = 1f;

        internal static bool Enabled;
        internal static bool TransparencyEnabled = true;
        internal static float StrokeWidth = 0.08f;
        // 当前预设颜色（sRGB），由 Plugin 在配置或 14MV 存档变化时重建
        internal static IReadOnlyList<Color> Colors = Array.Empty<Color>();

        internal static bool Active => _active;

        internal static Color CurrentColor
        {
            get
            {
                if (Colors == null || Colors.Count == 0)
                {
                    return Color.white;
                }
                int index = ((_colorIndex % Colors.Count) + Colors.Count) % Colors.Count;
                return Colors[index];
            }
        }

        private static bool OnBoard(Draw d) =>
            d != null && d.current_page == Plugin.BoardPage && !string.IsNullOrEmpty(MV.current_variant);

        // 画图模式下让游戏 Update 的棋盘命中判定拿不到棋盘内坐标
        internal static bool BlocksBoardPointer() => Enabled && _active && OnBoard(Global.manager);

        // 画图模式下右键用于擦除，屏蔽游戏右键查询词义
        internal static bool BlocksWordLookup() =>
            Enabled && _active && OnBoard(Global.manager) && Input.GetMouseButton(1);

        // 页面重绘后重建画图按钮（文字槽位会被游戏复用，每次 UpdateText1 后都要重新写入）
        internal static void OnBoardDrawn(Draw d, Color normalColor)
        {
            _buttonGlyphs.Clear();
            if (!Enabled || !OnBoard(d))
            {
                return;
            }
            List<AlienCharacter> glyphs = d.Write(ButtonWord, 12, ButtonColumn, ButtonRow, isLeft: false, isUp: true,
                showTranslation: true, d.text_linewidth, ButtonSector, 1f, nospacing: true);
            if (glyphs != null)
            {
                _buttonGlyphs.AddRange(glyphs);
            }
            ApplyButtonColor(normalColor);
        }

        // 新题、换变体或离开棋盘页时清空涂鸦并退出画图模式
        internal static void Reset()
        {
            ReleaseStrokes();
            _active = false;
            _appliedAlpha = 1f;
        }

        // 非画图模式下悬停在画图按钮上时返回 true，用于显示可点击光标
        internal static bool HoverButton()
        {
            if (!Enabled || !OnBoard(Global.manager))
            {
                return false;
            }
            AlienCharacter ac = GlyphUnderMouse();
            return ac != null && ac.sector == ButtonSector;
        }

        // 画图模式下光标箭头使用当前画笔颜色
        internal static bool TryGetCursorColor(ref Color color)
        {
            if (!_active || !Enabled)
            {
                return false;
            }
            color = CurrentColor;
            return true;
        }

        // 每帧在 LateUpdate 中调用
        internal static void Tick(Draw d, Color normalColor)
        {
            if (!Enabled || !OnBoard(d))
            {
                Reset();
                _buttonGlyphs.Clear();
                return;
            }
            HandleButtonClick(normalColor);
            if (_active)
            {
                CycleColor();
            }
            ApplyButtonColor(normalColor);
            ApplyStrokeAlpha();
            if (!_active)
            {
                FinishStroke();
                return;
            }
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }
            Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
            Vector2 mouse = new Vector2(world.x, world.y);
            bool inPanel = InPanel(d, mouse);
            if (Input.GetMouseButtonDown(0) && inPanel && !OverExcludedUi())
            {
                StartStroke(d, mouse);
            }
            if (_activeStroke != null)
            {
                if (!Input.GetMouseButton(0) || !inPanel)
                {
                    FinishStroke();
                }
                else
                {
                    AppendPoint(mouse);
                }
            }
            if (Input.GetMouseButton(1) && inPanel)
            {
                EraseAt(mouse);
            }
            if (Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                UndoLastStroke();
            }
        }

        private static void HandleButtonClick(Color normalColor)
        {
            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }
            AlienCharacter ac = GlyphUnderMouse();
            if (ac == null || ac.sector != ButtonSector)
            {
                return;
            }
            _active = !_active;
            FinishStroke();
            ApplyButtonColor(normalColor);
        }

        private static void ApplyButtonColor(Color normalColor)
        {
            Color color = _active ? CurrentColor : normalColor;
            foreach (AlienCharacter ac in _buttonGlyphs)
            {
                if (ac != null && ac.sp != null && ac.sp.color != color)
                {
                    ac.sp.color = color;
                }
            }
        }

        private static float StrokeAlpha() =>
            _active || !TransparencyEnabled ? 1f : InactiveAlpha;

        // 离开画图模式后笔迹变为半透明（可配置关闭），重新进入画图模式恢复不透明
        private static void ApplyStrokeAlpha()
        {
            float alpha = StrokeAlpha();
            if (Mathf.Approximately(alpha, _appliedAlpha))
            {
                return;
            }
            _appliedAlpha = alpha;
            foreach (Stroke stroke in _strokes)
            {
                ApplyStrokeColor(stroke);
            }
        }

        private static void ApplyStrokeColor(Stroke stroke)
        {
            LineRenderer line = stroke.Renderer;
            if (line == null)
            {
                return;
            }
            Color color = stroke.BaseColor;
            color.a = _appliedAlpha;
            line.startColor = color;
            line.endColor = color;
        }

        private static void CycleColor()
        {
            float scroll = Input.mouseScrollDelta.y;
            if (scroll == 0f || Colors == null || Colors.Count == 0)
            {
                return;
            }
            int count = Colors.Count;
            _colorIndex = (_colorIndex + (scroll > 0f ? 1 : -1) + count) % count;
        }

        private static AlienCharacter GlyphUnderMouse()
        {
            Camera cam = Camera.main;
            if (cam == null || !Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out RaycastHit hit)
                || hit.transform == null)
            {
                return null;
            }
            AlienCharacter ac = hit.transform.GetComponentInParent<AlienCharacter>();
            return ac != null && ac.gameObject.activeInHierarchy ? ac : null;
        }

        // 点击画图按钮或 InterfaceTweaks 设置按钮时不开始新笔画
        private static bool OverExcludedUi()
        {
            AlienCharacter ac = GlyphUnderMouse();
            return ac != null && (ac.sector == ButtonSector || ac.sector == ToggleSector);
        }

        // 右下区域：与现有底板范围一致（水平分隔线以下、竖直分隔线右侧）
        private static bool InPanel(Draw d, Vector2 point)
        {
            float top = ScreenHalfHeight - LineHeight * (d.right_text_up_line + 1);
            return point.x >= 0f && point.x <= ScreenHalfWidth
                && point.y >= -ScreenHalfHeight && point.y <= top;
        }

        private static void StartStroke(Draw d, Vector2 point)
        {
            FinishStroke();
            LineRenderer line = d.DrawLineRenderer(Vector2.zero, Vector2.zero, 0);
            if (line == null)
            {
                return;
            }
            line.gameObject.name = "MinesweeperTweaks Paint Stroke";
            line.useWorldSpace = true;
            line.startWidth = StrokeWidth;
            line.endWidth = StrokeWidth;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            // LineRenderer 与 SpriteRenderer 一样由 Unity 自动完成 sRGB 转换，直接写入调色板颜色；
            // 若额外调用 Palette.ToUnity 会把颜色压暗，导致与字形和光标颜色不一致
            Color baseColor = CurrentColor;
            baseColor.a = 1f;
            Stroke stroke = new Stroke { Renderer = line, BaseColor = baseColor };
            stroke.Points.Add(point);
            _strokes.Add(stroke);
            _activeStroke = stroke;
            _appliedAlpha = StrokeAlpha();
            ApplyStrokeColor(stroke);
            SyncRenderer(stroke);
        }

        private static void AppendPoint(Vector2 point)
        {
            if (_activeStroke == null)
            {
                return;
            }
            List<Vector2> points = _activeStroke.Points;
            if (points.Count > 0 && Vector2.Distance(points[points.Count - 1], point) < MinPointDistance)
            {
                return;
            }
            points.Add(point);
            SyncRenderer(_activeStroke);
        }

        private static void SyncRenderer(Stroke stroke)
        {
            LineRenderer line = stroke.Renderer;
            if (line == null)
            {
                return;
            }
            int count = stroke.Points.Count;
            if (count <= 0)
            {
                line.positionCount = 0;
                return;
            }
            if (count == 1)
            {
                // 单点至少给两个顶点才能显示出一个圆点
                line.positionCount = 2;
                Vector2 p = stroke.Points[0];
                line.SetPosition(0, new Vector3(p.x, p.y, StrokeZ));
                line.SetPosition(1, new Vector3(p.x + 0.001f, p.y, StrokeZ));
                return;
            }
            line.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = stroke.Points[i];
                line.SetPosition(i, new Vector3(p.x, p.y, StrokeZ));
            }
        }

        private static void FinishStroke()
        {
            if (_activeStroke == null)
            {
                return;
            }
            Stroke stroke = _activeStroke;
            _activeStroke = null;
            if (stroke.Points.Count == 0)
            {
                RemoveStroke(stroke);
                return;
            }
            if (stroke.Points.Count == 1)
            {
                // 单击也留下一个点
                stroke.Points.Add(stroke.Points[0] + new Vector2(0.001f, 0f));
                SyncRenderer(stroke);
            }
        }

        private static void RemoveStroke(Stroke stroke)
        {
            _strokes.Remove(stroke);
            if (_activeStroke == stroke)
            {
                _activeStroke = null;
            }
            if (stroke.Renderer != null)
            {
                UnityEngine.Object.Destroy(stroke.Renderer.gameObject);
                stroke.Renderer = null;
            }
        }

        private static void ReleaseStrokes()
        {
            _activeStroke = null;
            foreach (Stroke stroke in _strokes)
            {
                if (stroke.Renderer != null)
                {
                    UnityEngine.Object.Destroy(stroke.Renderer.gameObject);
                    stroke.Renderer = null;
                }
            }
            _strokes.Clear();
        }

        private static void UndoLastStroke()
        {
            if (_activeStroke != null || _strokes.Count == 0)
            {
                return;
            }
            RemoveStroke(_strokes[_strokes.Count - 1]);
        }

        // 碰到任意一条线即整条移除
        private static void EraseAt(Vector2 point)
        {
            float threshold = StrokeWidth * 0.5f + EraserMargin;
            for (int i = _strokes.Count - 1; i >= 0; i--)
            {
                Stroke stroke = _strokes[i];
                if (stroke != _activeStroke && DistanceToStroke(point, stroke) <= threshold)
                {
                    RemoveStroke(stroke);
                }
            }
        }

        private static float DistanceToStroke(Vector2 point, Stroke stroke)
        {
            List<Vector2> points = stroke.Points;
            if (points.Count == 0)
            {
                return float.MaxValue;
            }
            if (points.Count == 1)
            {
                return Vector2.Distance(point, points[0]);
            }
            float best = float.MaxValue;
            for (int i = 1; i < points.Count; i++)
            {
                float distance = DistanceToSegment(point, points[i - 1], points[i]);
                if (distance < best)
                {
                    best = distance;
                }
            }
            return best;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSquared = ab.sqrMagnitude;
            if (lengthSquared <= Mathf.Epsilon)
            {
                return Vector2.Distance(p, a);
            }
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSquared);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
