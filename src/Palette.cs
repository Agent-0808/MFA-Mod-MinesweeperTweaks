using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using BepInEx;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MinesweeperTweaks
{
    // 小游戏页面使用的配色，默认值取自 14 Minesweeper Variants 的默认主题
    internal struct Palette
    {
        internal Color Background;
        internal Color Foreground;
        internal Color Flag;
        internal Color Unrevealed;
        internal Color Hint;
        internal Color Error;

        internal static readonly Palette Default = new Palette
        {
            Background = new Color(0x37 / 255f, 0x37 / 255f, 0x37 / 255f),
            Foreground = new Color(1f, 1f, 1f),
            Flag = new Color(1f, 0xBF / 255f, 0f),
            Unrevealed = new Color(0f, 0f, 0f),
            Hint = new Color(0f, 0x98 / 255f, 0f),
            Error = new Color(1f, 0f, 0f),
        };

        // 14MV 存档与配置中的颜色是 sRGB；SpriteRenderer.color 由 Unity 自动转换，但 Shapes2D 的材质颜色
        // 直接按线性值处理，写入 Shape 前需要手动做 sRGB -> Linear 转换，否则深色会被提亮
        internal static Color ToUnity(Color srgb) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? srgb.linear : srgb;
    }

    // 读取 14 Minesweeper Variants 的本地存档配色
    internal static class PaletteLoader
    {
        private const string SaveFileName = "minevar_v2.save";
        private const string UserDataDir = "Minesweeper Variants";

        // 14MV 默认画图预设色（Options.PaintColorPresets），存档不可读时使用
        internal static readonly Color[] DefaultPaintColors =
        {
            new Color(1f, 1f, 0f),
            new Color(1f, 0f, 0f),
            new Color(0f, 0f, 1f),
            new Color(0.63f, 0.13f, 0.94f),
            new Color(1f, 1f, 1f),
            new Color(0f, 1f, 1f),
            new Color(1f, 0.65f, 0f),
            new Color(0f, 1f, 0f),
            new Color(1f, 0f, 0.65625f),
        };

        // 配置留空时自动探测存档位置；均不存在时返回第一个候选路径用于日志提示
        internal static string ResolveSavePath(string overridePath)
        {
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                string path = overridePath.Trim();
                return Path.IsPathRooted(path) ? path : Path.Combine(Paths.ConfigPath, path);
            }
            List<string> candidates = CandidatePaths();
            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            return candidates[0];
        }

        private static List<string> CandidatePaths()
        {
            List<string> roots = new List<string>();
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                roots.Add(Path.Combine(appData, "Godot", "app_userdata"));
                roots.Add(Path.Combine(appData, "godot", "app_userdata"));
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                roots.Add(Path.Combine(home, "Library", "Application Support", "Godot", "app_userdata"));
            }
            else
            {
                string dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
                if (string.IsNullOrWhiteSpace(dataHome))
                {
                    dataHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
                }
                roots.Add(Path.Combine(dataHome, "godot", "app_userdata"));
                roots.Add(Path.Combine(dataHome, "Godot", "app_userdata"));
            }
            List<string> candidates = new List<string>();
            foreach (string root in roots)
            {
                candidates.Add(Path.Combine(root, UserDataDir, SaveFileName));
            }
            return candidates;
        }

        // 解析失败或字段缺失时保留 Palette.Default 对应的值
        internal static bool TryLoadSave(string path, out Palette palette, out string error)
        {
            palette = Palette.Default;
            error = null;
            if (!File.Exists(path))
            {
                error = $"未找到 14MV 存档：{path}";
                return false;
            }
            try
            {
                JObject root = JObject.Parse(File.ReadAllText(path));
                if (!(root["Options"] is JObject options))
                {
                    error = $"14MV 存档缺少 Options：{path}";
                    return false;
                }
                ReadColor(options["BackgroundColor"], ref palette.Background);
                ReadColor(options["ForegroundColor"], ref palette.Foreground);
                ReadColor(options["FlagColor"], ref palette.Flag);
                ReadColor(options["UnrevealedCellColor"], ref palette.Unrevealed);
                ReadColor(options["HintColor"], ref palette.Hint);
                ReadColor(options["ErrorColor"], ref palette.Error);
                return true;
            }
            catch (Exception e)
            {
                error = $"无法解析 14MV 存档 {path}：{e.Message}";
                return false;
            }
        }

        // 读取 14MV 存档中的画图预设色（Options.PaintColorPresets）；缺失或解析失败返回 null
        internal static List<Color> LoadPaintColors(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }
            try
            {
                JObject root = JObject.Parse(File.ReadAllText(path));
                if (!(root["Options"] is JObject options) || !(options["PaintColorPresets"] is JArray presets))
                {
                    return null;
                }
                List<Color> colors = new List<Color>();
                foreach (JToken token in presets)
                {
                    if (TryReadColor(token, out Color color))
                    {
                        colors.Add(color);
                    }
                }
                return colors.Count > 0 ? colors : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void ReadColor(JToken token, ref Color color)
        {
            if (TryReadColor(token, out Color parsed))
            {
                color = parsed;
            }
        }

        private static bool TryReadColor(JToken token, out Color color)
        {
            color = default;
            if (!(token is JObject obj))
            {
                return false;
            }
            try
            {
                if (obj["r8"] != null && obj["g8"] != null && obj["b8"] != null)
                {
                    color = new Color(
                        obj.Value<int>("r8") / 255f,
                        obj.Value<int>("g8") / 255f,
                        obj.Value<int>("b8") / 255f,
                        obj["a8"] != null ? obj.Value<int>("a8") / 255f : 1f);
                    return true;
                }
                if (obj["r"] != null && obj["g"] != null && obj["b"] != null)
                {
                    color = new Color(
                        obj.Value<float>("r"),
                        obj.Value<float>("g"),
                        obj.Value<float>("b"),
                        obj["a"] != null ? obj.Value<float>("a") : 1f);
                    return true;
                }
            }
            catch (Exception)
            {
                // 单个颜色字段格式异常时按未读到该颜色处理
            }
            return false;
        }

        internal static bool TryParseHex(string value, out Color color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }
            string text = value.Trim();
            if (!text.StartsWith("#"))
            {
                text = "#" + text;
            }
            return ColorUtility.TryParseHtmlString(text, out color);
        }
    }
}
