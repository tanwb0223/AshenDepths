using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Shared custom-drawn panel helpers (window frame, slots, item tooltip).</summary>
public static class PanelKit
{
    /// <summary>Close button rect: a 16x14 box centered inside the 17px title strip, 8px from the right frame edge.</summary>
    public static Rect2 CloseRect(Rect2 win) => new(win.End.X - 26, win.Position.Y + 7, 16, 14);

    public static void DrawWindow(CanvasItem ci, Rect2 win, string title)
    {
        UiKit.DrawBox(ci, "ui/panel.png", win, 8);
        // title strip (kept clear of the close button on the right)
        var crStrip = CloseRect(win);
        float stripW = Mathf.Max(0f, crStrip.Position.X - 4f - (win.Position.X + 6));
        ci.DrawRect(new Rect2(win.Position.X + 6, win.Position.Y + 6, stripW, 17), new Color(0.07f, 0.06f, 0.11f, 0.9f));
        ci.DrawRect(new Rect2(win.Position.X + 6, win.Position.Y + 23, win.Size.X - 12, 1), new Color(0.35f, 0.3f, 0.46f, 0.7f));
        UiKit.DrawText(ci, title, win.Position.X + 12, win.Position.Y + 8, UiKit.Gold, 12);

        // close button: centered box + crisp 7x7 pixel "x" drawn with diagonal lines (exact centering)
        var cr = CloseRect(win);
        bool hover = ci is Control ctrl && cr.HasPoint(ctrl.GetLocalMousePosition());
        Color bg = hover ? new Color(0.32f, 0.14f, 0.16f, 0.98f) : new Color(0.16f, 0.085f, 0.1f, 0.95f);
        Color border = hover ? new Color(0.85f, 0.45f, 0.45f, 0.95f) : new Color(0.42f, 0.25f, 0.27f, 0.9f);
        ci.DrawRect(cr, bg);
        ci.DrawRect(new Rect2(cr.Position.X, cr.Position.Y, cr.Size.X, 1), border);
        ci.DrawRect(new Rect2(cr.Position.X, cr.End.Y - 1, cr.Size.X, 1), border);
        ci.DrawRect(new Rect2(cr.Position.X, cr.Position.Y, 1, cr.Size.Y), border);
        ci.DrawRect(new Rect2(cr.End.X - 1, cr.Position.Y, 1, cr.Size.Y), border);
        Color glyph = hover ? new Color("#fff0f0") : new Color("#e8a0a0");
        int gx = (int)cr.Position.X + 4;   // 7x7 glyph centered in 16x14 box
        int gy = (int)cr.Position.Y + 3;
        for (int i = 0; i < 7; i++)
        {
            ci.DrawRect(new Rect2(gx + i, gy + i, 1, 1), glyph);
            ci.DrawRect(new Rect2(gx + 6 - i, gy + i, 1, 1), glyph);
        }
    }

    /// <summary>Compact pagination widget: [<] page/pages [>] drawn inside a title strip.</summary>
    public static class Pager
    {
        public static Rect2 Prev(Rect2 bar) => new(bar.Position.X, bar.Position.Y, 18, bar.Size.Y);
        public static Rect2 Next(Rect2 bar) => new(bar.End.X - 18, bar.Position.Y, 18, bar.Size.Y);
        public static Rect2 Label(Rect2 bar) => new(bar.Position.X + 20, bar.Position.Y, bar.Size.X - 40, bar.Size.Y);

        public static void Draw(CanvasItem ci, Rect2 bar, int page, int pages, bool hovPrev, bool hovNext)
        {
            Color bg = new Color(0.07f, 0.06f, 0.11f, 0.9f);
            Color border = new Color(0.35f, 0.3f, 0.46f, 0.75f);
            foreach (var (r, hov, glyph) in new[] { (Prev(bar), hovPrev, "<"), (Next(bar), hovNext, ">") })
            {
                ci.DrawRect(r, hov ? new Color(0.2f, 0.17f, 0.3f, 0.95f) : bg);
                ci.DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), border);
                ci.DrawRect(new Rect2(r.Position.X, r.End.Y - 1, r.Size.X, 1), border);
                ci.DrawRect(new Rect2(r.Position.X, r.Position.Y, 1, r.Size.Y), border);
                ci.DrawRect(new Rect2(r.End.X - 1, r.Position.Y, 1, r.Size.Y), border);
                UiKit.DrawText(ci, glyph, r.Position.X + r.Size.X / 2f, r.Position.Y + 2, hov ? Colors.White : UiKit.TextCol, 12, false, 1);
            }
            var lr = Label(bar);
            UiKit.DrawText(ci, $"{page + 1}/{pages}", lr.Position.X + lr.Size.X / 2f, lr.Position.Y + 2, UiKit.Gold, 12, false, 1);
        }

        public static bool HandleClick(Rect2 bar, Vector2 pos, ref int page, int pages)
        {
            if (Prev(bar).HasPoint(pos))
            {
                page = (page - 1 + pages) % pages;
                return true;
            }
            if (Next(bar).HasPoint(pos))
            {
                page = (page + 1) % pages;
                return true;
            }
            return false;
        }
    }

    public static void DrawSlot(CanvasItem ci, Rect2 r, bool hover)
    {
        UiKit.DrawBox(ci, hover ? "ui/slot_hover.png" : "ui/slot.png", r, 6);
    }

    public static void DrawItemIcon(CanvasItem ci, ItemInstance item, Rect2 slot)
    {
        if (item == null) return;
        int idx = item.IconIndex;
        var tex = UiKit.Tex("items/items.png");
        ci.DrawTextureRectRegion(tex, new Rect2(slot.Position.X + 3, slot.Position.Y + 3, 24, 24), new Rect2((idx % 4) * 48, (idx / 4) * 48, 48, 48));
    }

    public static Rect2 DrawTooltip(CanvasItem ci, ItemInstance item, Vector2 mouse, int playerLevel, bool equipped, bool hasSpace)
    {
        if (item == null) return new Rect2();
        var lines = new List<(string text, Color color)>();
        lines.Add((item.DisplayName, item.RarityColor));
        lines.Add(($"{item.BaseName} · {ItemGenerator.RarityName(item.RarityEnum)}", UiKit.Muted));
        lines.Add(($"物品等级 {item.Ilvl}   需要等级 {item.ReqLevel}", item.ReqLevel > playerLevel ? UiKit.Red : UiKit.Muted));
        if (!string.IsNullOrEmpty(item.ClassReq))
        {
            string cname = DataRegistry.ClassFor(item.ClassReq)?.Name ?? item.ClassReq;
            bool okClass = Game.I?.Data?.ClassId == item.ClassReq;
            lines.Add(($"职业限定：{cname}", okClass ? UiKit.Muted : UiKit.Red));
        }
        var combinedMods = ItemGenerator.CombinedMods(item);
        if (item.IsWeapon)
        {
            float asp = combinedMods.TryGetValue("attackSpeed", out float aspV) ? aspV : 0f;
            float df = combinedMods.TryGetValue("damageFlat", out float dfV) ? dfV : 0f;
            float aps = item.Base.Aps * (1f + asp / 100f);
            int dmin = item.Base.DmgMin + (int)df, dmax = item.Base.DmgMax + (int)df;
            lines.Add(($"伤害 {dmin} - {dmax}   攻速 {aps:0.00}", UiKit.TextCol));
            lines.Add(($"每秒伤害 {(dmin + dmax) * 0.5f * aps:0.0}", UiKit.Muted));
            string wt = item.Base.WeaponType;
            if (!string.IsNullOrEmpty(wt))
                lines.Add(($"{ItemGenerator.WeaponTypeName(wt)}：{ItemGenerator.WeaponTypeDesc(wt)}", new Color("#c8a860")));
        }
        if (item.Base.Block > 0)
            lines.Add(($"基础格挡 {item.Base.Block}%", UiKit.TextCol));
        if (item.Slot == "charm")
            lines.Add(("护符槽 · 提供额外被动属性", new Color("#c8a860")));
        lines.Add(("", UiKit.Muted));
        Color modCol = item.RarityEnum == ItemRarity.Normal ? UiKit.TextCol : new Color("#8ab0ff");
        if (item.Upgrade > 0)
            lines.Add(($"强化等级 +{item.Upgrade}/{ItemInstance.MaxUpgrade}", UiKit.Gold));
        foreach (var kv in ItemGenerator.OrderedMods(combinedMods))
            lines.Add((ItemGenerator.FormatMod(kv.Key, kv.Value), modCol));
        // sockets / gems
        if (item.SocketCount > 0)
        {
            string sockNames = "";
            for (int si = 0; si < item.SocketCount; si++)
            {
                if (si > 0) sockNames += "、";
                if (si < (item.Socketed?.Count ?? 0))
                {
                    var gem = DataRegistry.Gem(item.Socketed[si]);
                    sockNames += gem != null ? gem.Name : "?";
                }
                else sockNames += "空";
            }
            lines.Add(($"镶嵌孔 {item.Socketed?.Count ?? 0}/{item.SocketCount}：{sockNames}", new Color("#8ab0ff")));
        }
        // active runeword
        if (item.Runeword != null)
        {
            lines.Add(($"符文之语：{item.Runeword.Name}", new Color("#ffd84a")));
            lines.Add((item.Runeword.Desc ?? "", new Color("#d8a0ff")));
        }
        // unique special effects
        if (item.Specials != null && item.Specials.Count > 0)
        {
            foreach (var sp in item.Specials)
                if (sp != null) lines.Add(($"特效·{sp.Name}：{sp.Desc}", new Color("#d8a0ff")));
        }
        // set bonuses
        if (!string.IsNullOrEmpty(item.SetId))
        {
            var setDef = DataRegistry.SetFor(item.SetId);
            if (setDef != null)
            {
                int pieces = Game.I?.Data?.EquippedSetPieces(setDef.Id) ?? 0;
                int totalPieces = setDef.Pieces != null ? setDef.Pieces.Count : 3;
                lines.Add(($"套装：{setDef.Name}（已装备 {pieces}/{totalPieces}）", UiKit.Gold));
                if (setDef.Bonuses != null)
                {
                    foreach (var bonus in setDef.Bonuses)
                    {
                        if (bonus == null) continue;
                        var parts = new List<string>();
                        foreach (var kv in ItemGenerator.OrderedMods(bonus.Mods))
                            parts.Add(ItemGenerator.FormatMod(kv.Key, kv.Value));
                        if (bonus.Specials != null)
                            foreach (var sp in bonus.Specials)
                                if (sp != null) parts.Add(sp.Name);
                        string bl = $"{bonus.Pieces}件：" + string.Join(" · ", parts);
                        lines.Add((bl, pieces >= bonus.Pieces ? new Color("#9ae05a") : UiKit.Muted));
                    }
                }
            }
        }
        if (!string.IsNullOrEmpty(item.Flavor))
            lines.Add((item.Flavor, new Color("#c88a4a")));
        lines.Add(("", UiKit.Muted));
        if (!equipped) lines.Add(("出售价格 " + item.SellPrice + " 金币", UiKit.Gold));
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
        UiKit.DrawBox(ci, "ui/panel_dark.png", rect, 8);
        int ty = (int)y + 6;
        foreach (var l in lines)
        {
            if (l.text == "")
                ci.DrawRect(new Rect2((int)x + 8, ty + 6, width - 16, 1), new Color(0.3f, 0.27f, 0.4f, 0.7f));
            else
                UiKit.DrawText(ci, l.text, (int)x + 9, ty, l.color, 12);
            ty += lineH;
        }
        return rect;
    }

    /// <summary>Draws a side-by-side "equipped vs. candidate" stat comparison panel next to the item tooltip.</summary>
    public static void DrawComparison(CanvasItem ci, ItemInstance item, Rect2 tooltipRect, SaveData data)
    {
        if (item == null || data == null) return;
        string slot = data.SlotForComparison(item);
        ItemInstance current = null;
        data.Equipment.TryGetValue(slot, out current);
        var cur = data.ComputeStats();
        var next = data.ComputeStatsWith(item);

        var lines = new List<(string text, Color color)>();
        string curName = current != null ? current.DisplayName : "（空）";
        Color curCol = current != null ? current.RarityColor : UiKit.Muted;
        lines.Add(("当前装备：" + curName, curCol));

        float CurDps = cur.WeaponAps * (cur.WeaponMin + cur.WeaponMax) * 0.5f * (1f + cur.AttackSpeed / 100f);
        float NextDps = next.WeaponAps * (next.WeaponMin + next.WeaponMax) * 0.5f * (1f + next.AttackSpeed / 100f);

        void Add(string label, float a, float b, string fmt = "0", bool pct = false)
        {
            float d = b - a;
            if (Mathf.Abs(d) < 0.05f) return;
            Color c = d > 0f ? UiKit.Green : UiKit.Red;
            string sign = d > 0f ? "+" : "";
            string ds = sign + d.ToString(fmt) + (pct ? "%" : "");
            lines.Add(($"{label}  {ds}  ({a.ToString(fmt)} → {b.ToString(fmt)})", c));
        }

        Add("每秒伤害", CurDps, NextDps, "0.0");
        Add("伤害下限", cur.WeaponMin, next.WeaponMin, "0");
        Add("伤害上限", cur.WeaponMax, next.WeaponMax, "0");
        Add("生命上限", cur.MaxHp, next.MaxHp, "0");
        Add("法力上限", cur.MaxMp, next.MaxMp, "0");
        Add("防御", cur.Armor, next.Armor, "0");
        Add("攻击准确", cur.AttackRating, next.AttackRating, "0");
        Add("格挡几率", cur.BlockChance, next.BlockChance, "0", true);
        Add("暴击几率", cur.CritChance, next.CritChance, "0.0", true);
        Add("暴击伤害", cur.CritDamage, next.CritDamage, "0", true);
        Add("致命打击", cur.DeadlyStrike, next.DeadlyStrike, "0", true);
        Add("压碎打击", cur.CrushingBlow, next.CrushingBlow, "0", true);
        Add("抗性穿透", cur.Penetration, next.Penetration, "0", true);
        Add("攻击速度", cur.AttackSpeed, next.AttackSpeed, "0", true);
        Add("伤害加成", cur.DamagePct, next.DamagePct, "0", true);
        Add("独立增伤", cur.DamageMore, next.DamageMore, "0", true);
        Add("伤害", cur.DamageFlat, next.DamageFlat, "0");
        Add("法术强度", cur.SpellPower, next.SpellPower, "0");
        Add("物理抗性", cur.PhysicalRes, next.PhysicalRes, "0", true);
        Add("魔法抗性", cur.ResMagic, next.ResMagic, "0", true);
        Add("火焰抗性", cur.ResFire, next.ResFire, "0", true);
        Add("冰霜抗性", cur.ResCold, next.ResCold, "0", true);
        Add("闪电抗性", cur.ResLightning, next.ResLightning, "0", true);
        Add("毒素抗性", cur.ResPoison, next.ResPoison, "0", true);
        Add("生命偷取", cur.LifeLeech, next.LifeLeech, "0.0", true);
        Add("法力偷取", cur.ManaLeech, next.ManaLeech, "0.0", true);
        Add("移动速度", cur.MoveSpeed, next.MoveSpeed, "0", true);
        Add("寻宝", cur.MagicFind, next.MagicFind, "0", true);
        Add("力量", cur.Strength, next.Strength, "0");
        Add("敏捷", cur.Dexterity, next.Dexterity, "0");
        Add("体能", cur.Vitality, next.Vitality, "0");
        Add("精力", cur.Energy, next.Energy, "0");
        Add("生命回复", cur.HpRegen, next.HpRegen, "0.0");
        Add("法力回复", cur.MpRegen, next.MpRegen, "0.0");
        if (lines.Count == 1) lines.Add(("属性无变化", UiKit.Muted));

        int width = 172;
        foreach (var l in lines) width = Mathf.Max(width, (int)UiKit.TextSize(l.text, 12).X + 20);
        int lineH = 13;
        int height = 14 + lines.Count * lineH + 4;

        float x = tooltipRect.End.X + 6f;
        if (x + width > 636f) x = tooltipRect.Position.X - 6f - width;
        if (x < 4f) x = 4f;
        float y = tooltipRect.Position.Y;
        if (y + height > 354f) y = 354f - height;
        y = Mathf.Max(4f, y);

        var rect = new Rect2((int)x, (int)y, width, height);
        UiKit.DrawBox(ci, "ui/panel_dark.png", rect, 8);
        int ty = (int)y + 7;
        foreach (var l in lines)
        {
            UiKit.DrawText(ci, l.text, (int)x + 9, ty, l.color, 12);
            ty += lineH;
        }
    }
}
