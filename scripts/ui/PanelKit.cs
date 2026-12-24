using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Shared custom-drawn panel helpers (window frame, slots, item tooltip).</summary>
public static class PanelKit
{
    public static Rect2 CloseRect(Rect2 win) => new(win.End.X - 30, win.Position.Y + 6, 20, 18);

    public static void DrawWindow(CanvasItem ci, Rect2 win, string title)
    {
        ci.DrawStyleBox(UiKit.Style("ui/panel.png", 8, 4), win);
        ci.DrawRect(new Rect2(win.Position.X + 6, win.Position.Y + 6, win.Size.X - 12, 17), new Color(0.07f, 0.06f, 0.11f, 0.9f));
        ci.DrawRect(new Rect2(win.Position.X + 6, win.Position.Y + 23, win.Size.X - 12, 1), new Color(0.35f, 0.3f, 0.46f, 0.7f));
        UiKit.DrawText(ci, title, win.Position.X + 12, win.Position.Y + 8, UiKit.Gold, 12);
        var cr = CloseRect(win);
        ci.DrawRect(cr, new Color(0.18f, 0.1f, 0.12f, 0.9f));
        ci.DrawRect(new Rect2(cr.Position.X, cr.Position.Y, cr.Size.X, 1), new Color(0.45f, 0.3f, 0.3f, 0.8f));
        UiKit.DrawText(ci, "X", cr.Position.X + cr.Size.X / 2f, cr.Position.Y + 1, new Color("#e0a0a0"), 12, false, 1);
    }

    public static void DrawSlot(CanvasItem ci, Rect2 r, bool hover)
    {
        ci.DrawStyleBox(UiKit.Style(hover ? "ui/slot_hover.png" : "ui/slot.png", 6, 2), r);
    }

    public static void DrawItemIcon(CanvasItem ci, ItemInstance item, Rect2 slot)
    {
        if (item == null) return;
        int idx = item.IconIndex;
        var tex = UiKit.Tex("items/items.png");
        ci.DrawTextureRectRegion(tex, new Rect2(slot.Position.X + 3, slot.Position.Y + 3, 24, 24), new Rect2((idx % 4) * 24, (idx / 4) * 24, 24, 24));
    }

    public static void DrawTooltip(CanvasItem ci, ItemInstance item, Vector2 mouse, int playerLevel, bool equipped, bool hasSpace)
    {
        if (item == null) return;
        var lines = new List<(string text, Color color)>();
        lines.Add((item.DisplayName, item.RarityColor));
        lines.Add(($"{item.BaseName} · {ItemGenerator.RarityName(item.RarityEnum)}", UiKit.Muted));
        lines.Add(($"物品等级 {item.Ilvl}   需要等级 {item.ReqLevel}", item.ReqLevel > playerLevel ? UiKit.Red : UiKit.Muted));
        if (item.IsWeapon)
        {
            float asp = item.Mods.TryGetValue("attackSpeed", out float aspV) ? aspV : 0f;
            float df = item.Mods.TryGetValue("damageFlat", out float dfV) ? dfV : 0f;
            float aps = item.Base.Aps * (1f + asp / 100f);
            int dmin = item.Base.DmgMin + (int)df, dmax = item.Base.DmgMax + (int)df;
            lines.Add(($"伤害 {dmin} - {dmax}   攻速 {aps:0.00}", UiKit.TextCol));
            lines.Add(($"每秒伤害 {(dmin + dmax) * 0.5f * aps:0.0}", UiKit.Muted));
            string wt = item.Base.WeaponType;
            if (!string.IsNullOrEmpty(wt))
                lines.Add(($"{ItemGenerator.WeaponTypeName(wt)}：{ItemGenerator.WeaponTypeDesc(wt)}", new Color("#c8a860")));
        }
        lines.Add(("", UiKit.Muted));
        Color modCol = item.RarityEnum == ItemRarity.Normal ? UiKit.TextCol : new Color("#8ab0ff");
        foreach (var kv in ItemGenerator.OrderedMods(item.Mods))
            lines.Add((ItemGenerator.FormatMod(kv.Key, kv.Value), modCol));
        if (!string.IsNullOrEmpty(item.Flavor))
            lines.Add((item.Flavor, new Color("#c88a4a")));
        lines.Add(("", UiKit.Muted));
        if (!equipped) lines.Add(($"出售价格 {item.SellPrice} 金币", UiKit.Gold));
        string hint = equipped ? (hasSpace ? "左键 卸下" : "背包已满，无法卸下") : "左键 装备 · 右键 丢弃 · Shift+右键 出售";
        lines.Add((hint, UiKit.Muted));

        int width = 150;
        foreach (var l in lines) width = Mathf.Max(width, (int)UiKit.TextSize(l.text, 12).X + 22);
        int lineH = 13;
        int height = 12 + lines.Count * lineH;
        float x = mouse.X + 14, y = mouse.Y + 10;
        if (x + width > 636) x = mouse.X - width - 8;
        if (y + height > 354) y = 354 - height;
        x = Mathf.Max(4, x);
        y = Mathf.Max(4, y);
        var rect = new Rect2((int)x, (int)y, width, height);
        ci.DrawStyleBox(UiKit.Style("ui/panel_dark.png", 8, 4), rect);
        int ty = (int)y + 6;
        foreach (var l in lines)
        {
            if (l.text == "")
                ci.DrawRect(new Rect2((int)x + 8, ty + 6, width - 16, 1), new Color(0.3f, 0.27f, 0.4f, 0.7f));
            else
                UiKit.DrawText(ci, l.text, (int)x + 9, ty, l.color, 12);
            ty += lineH;
        }
    }
}
