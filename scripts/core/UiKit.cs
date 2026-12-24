using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Shared UI helpers: pixel font, cached textures, 9-patch styles, drawing helpers.</summary>
public static class UiKit
{
    public static FontFile Font;
    private static readonly Dictionary<string, Texture2D> TexCache = new();
    private static readonly Dictionary<string, StyleBoxTexture> StyleCache = new();
    private static readonly Dictionary<string, StyleBoxEmpty> EmptyCache = new();

    public static readonly Color TextCol = new("#d8d4c8");
    public static readonly Color Muted = new("#8a8698");
    public static readonly Color Gold = new("#f2d16b");
    public static readonly Color Red = new("#e85a4a");
    public static readonly Color Green = new("#7ac74f");
    public static readonly Color Blue = new("#7c9cff");
    public static readonly Color Orange = new("#ff9a3c");
    public static readonly Color Dark = new("#0c0a12");

    public static void Init()
    {
        if (Font != null) return;
        Font = GD.Load<FontFile>("res://fonts/zpix.ttf");
        if (Font != null)
        {
            Font.Antialiasing = TextServer.FontAntialiasing.None;
            Font.Hinting = TextServer.Hinting.None;
            Font.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
            Font.ForceAutohinter = false;
            Font.MultichannelSignedDistanceField = false;
            Font.GenerateMipmaps = false;
        }
    }

    private static Texture2D _placeholder;

    /// <summary>Returns a 1x1 fallback texture for missing assets so draw calls never pass null.</summary>
    private static Texture2D Placeholder()
    {
        if (_placeholder != null) return _placeholder;
        var img = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        img.Fill(new Color(1f, 0f, 1f, 1f));
        _placeholder = ImageTexture.CreateFromImage(img);
        return _placeholder;
    }

    public static Texture2D Tex(string path)
    {
        if (!TexCache.TryGetValue(path, out var t))
        {
            t = GD.Load<Texture2D>("res://art/" + path);
            if (t == null)
            {
                GD.PrintErr("Missing texture: " + path);
                t = Placeholder();
            }
            TexCache[path] = t;
        }
        return t;
    }

    public static StyleBoxTexture Style(string texPath, int margin = 8, int content = 4)
    {
        string key = texPath + "|" + margin + "|" + content;
        if (StyleCache.TryGetValue(key, out var sb)) return sb;
        sb = new StyleBoxTexture { Texture = Tex(texPath) };
        sb.TextureMarginLeft = margin;
        sb.TextureMarginRight = margin;
        sb.TextureMarginTop = margin;
        sb.TextureMarginBottom = margin;
        sb.ContentMarginLeft = content;
        sb.ContentMarginRight = content;
        sb.ContentMarginTop = content;
        sb.ContentMarginBottom = content;
        StyleCache[key] = sb;
        return sb;
    }

    public static StyleBoxEmpty Empty()
    {
        if (!EmptyCache.TryGetValue("e", out var sb)) { sb = new StyleBoxEmpty(); EmptyCache["e"] = sb; }
        return sb;
    }

    /// <summary>Releases cached resources so nothing is still referenced when the engine shuts down.</summary>
    public static void ClearCaches()
    {
        TexCache.Clear();
        StyleCache.Clear();
        EmptyCache.Clear();
        SkillIcons.ClearCache();
        NpcSprite.ClearCache();
        Font = null;
        _placeholder = null;
    }

    public static Vector2 TextSize(string text, int size = 12)
    {
        if (Font == null) return new Vector2(text.Length * size * 0.6f, size);
        return Font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
    }

    /// <summary>Wraps text to the given pixel width, breaking at CJK characters or spaces.</summary>
    public static List<string> WrapText(string text, float maxWidth, int size = 12)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) { lines.Add(""); return lines; }
        foreach (var para in text.Split('\n'))
        {
            if (para.Length == 0) { lines.Add(""); continue; }
            var cur = new System.Text.StringBuilder();
            float curW = 0f;
            foreach (char ch in para)
            {
                float cw = Font != null ? Font.GetStringSize(ch.ToString(), HorizontalAlignment.Left, -1, size).X : size * 0.6f;
                if (curW + cw > maxWidth && cur.Length > 0)
                {
                    lines.Add(cur.ToString());
                    cur.Clear();
                    curW = 0f;
                }
                cur.Append(ch);
                curW += cw;
            }
            if (cur.Length > 0) lines.Add(cur.ToString());
        }
        return lines;
    }

    public static float LineHeight(int size = 12) => Font?.GetHeight(size) ?? size;

    /// <summary>Draw text with top-left anchor. align: 0 left, 1 center, 2 right.</summary>
    public static void DrawText(CanvasItem ci, string text, float x, float yTop, Color color, int size = 12, bool outline = false, int align = 0)
    {
        if (Font == null || string.IsNullOrEmpty(text)) return;
        var sz = TextSize(text, size);
        float px = align == 1 ? x - sz.X / 2f : align == 2 ? x - sz.X : x;
        float baseline = yTop + Font.GetAscent(size);
        var pos = new Vector2(MathF.Round(px), MathF.Round(baseline));
        if (outline)
            ci.DrawStringOutline(Font, pos, text, HorizontalAlignment.Left, -1, size, 2, new Color(0.04f, 0.03f, 0.07f, 0.95f));
        ci.DrawString(Font, pos, text, HorizontalAlignment.Left, -1, size, color);
    }

    public static void DrawTextShadow(CanvasItem ci, string text, float x, float yTop, Color color, int size = 12, int align = 0)
    {
        DrawText(ci, text, x + 1, yTop + 1, new Color(0.03f, 0.02f, 0.05f, 0.85f), size, false, align);
        DrawText(ci, text, x, yTop, color, size, false, align);
    }

    public static Label MakeLabel(string text, int size = 12, Color? color = null)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", Font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? TextCol);
        return l;
    }

    public static Button MakeButton(string text, Action onPress, int minW = 0, int minH = 0)
    {
        var b = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(minW, minH),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        b.AddThemeStyleboxOverride("normal", Style("ui/button.png", 8, 6));
        b.AddThemeStyleboxOverride("hover", Style("ui/button_hover.png", 8, 6));
        b.AddThemeStyleboxOverride("pressed", Style("ui/button_pressed.png", 8, 6));
        b.AddThemeStyleboxOverride("focus", Style("ui/button_hover.png", 8, 6));
        b.AddThemeStyleboxOverride("disabled", Style("ui/button.png", 8, 6));
        b.AddThemeFontOverride("font", Font);
        b.AddThemeFontSizeOverride("font_size", 12);
        b.AddThemeColorOverride("font_color", new Color("#e8e0cc"));
        b.AddThemeColorOverride("font_hover_color", new Color("#fff2c0"));
        b.AddThemeColorOverride("font_pressed_color", new Color("#ffd45a"));
        b.AddThemeColorOverride("font_focus_color", new Color("#e8e0cc"));
        b.AddThemeColorOverride("font_disabled_color", new Color("#6a6678"));
        b.MouseEntered += () => AudioManager.I?.PlaySfx("ui_hover", -10f, 0.02f);
        if (onPress != null)
        {
            b.Pressed += () =>
            {
                AudioManager.I?.PlaySfx("ui_click", -6f, 0.03f);
                onPress();
            };
        }
        return b;
    }
}

/// <summary>Generic Node2D that delegates drawing to a callback (health bars, labels, particles).</summary>
public partial class DrawNode : Node2D
{
    public Action<DrawNode> OnDraw;
    public override void _Draw()
    {
        OnDraw?.Invoke(this);
    }
}
