using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Runtime-generated hero sprite sheet that visibly reflects equipped gear:
/// weapon type (sword / dagger / axe / mace / wand / greatsword), offhand shield,
/// armor tier (cloth / leather / chain / plate), helm, boots, gloves, belt and
/// rarity accents (magic blue / rare gold / unique orange).
/// Layout matches art/actors/actors.json: 7 cols x 3 rows (down / up / side), 32x32 cells,
/// cols 0-3 = walk, 4-6 = attack (windup / strike / recover).
/// </summary>
public static class HeroSprite
{
    public const int Cell = 32, Cols = 7, Rows = 3;
    /// <summary>Native 2x texture cell (drawn at 0.5 logical scale; logical grid stays 32px).</summary>
    public const int TexCell = Cell * 2;
    private const int Hi = 2;
    private static readonly Dictionary<string, ImageTexture> Cache = new();

    // ------------------------------------------------------------------ palette

    private struct Gear
    {
        public string ClassId;
        public string WeaponKind;
        public float WeaponScale;
        public int WeaponTier;
        public string ArmorBase;
        public string HelmBase;
        public string OffhandBase;
        public bool HasBoots, HasGloves, HasBelt;
        public Color Accent;
        public bool HasAccent;
        public Color Cloth, ClothL, ClothD;
        public Color Armor, ArmorL, ArmorD;
        public Color Helm, HelmL, HelmD;
        public Color Boot, BootL;
        public Color Glove, GloveL;
        public Color Metal, MetalL, MetalD;
        public Color Blade, BladeL, BladeD;
        public Color Skin, SkinL, SkinD;
        public Color Wood, WoodL, WoodD;
        public Color Eye;
    }

    public static readonly (string id, string name, string desc)[] Appearances =
    {
        ("", "默认", "职业基础配色"),
        ("ember", "余烬行者", "赤金斗篷 · 火眼"),
        ("frost", "霜语者", "冰蓝斗篷 · 霜眼"),
        ("storm", "雷鸣者", "电紫斗篷 · 金雷眼"),
        ("venom", "瘴毒者", "毒绿斗篷 · 碧眼"),
        ("royal", "星辉贵族", "紫金斗篷 · 星眼"),
        ("ash", "灰烬遗民", "灰白斗篷 · 余烬眼"),
        ("blood", "血誓者", "暗红斗篷 · 血眼"),
    };

    public static (Color cloth, Color clothL, Color clothD, Color eye) AppearanceColors(string id) => id switch
    {
        "ember" => (C("#7a3a22"), C("#b85a34"), C("#4a2014"), C("#ffb040")),
        "frost" => (C("#2c4a7a"), C("#4e78b8"), C("#182a4a"), C("#9ae0ff")),
        "storm" => (C("#4a3a7a"), C("#7a5cc0"), C("#2a1e4a"), C("#ffe066")),
        "venom" => (C("#3a5a2a"), C("#5c8a42"), C("#22341a"), C("#b8f070")),
        "royal" => (C("#5a3a7a"), C("#8a5cb8"), C("#341e4a"), C("#e0b0ff")),
        "ash" => (C("#5a5a62"), C("#8a8a96"), C("#34343c"), C("#ffd45a")),
        "blood" => (C("#6a2222"), C("#a03a3a"), C("#3e1212"), C("#ff6a5a")),
        _ => (C("#39496b"), C("#566d96"), C("#232d46"), C("#ffd45a")),
    };

    /// <summary>Appearance theme id -> unlock condition text (empty = always available).</summary>
    public static string AppearanceUnlockHint(string id) => id switch
    {
        "ember" => "到达第 5 层解锁",
        "frost" => "击败灰烬守望者解锁",
        "storm" => "击败深渊领主解锁",
        "venom" => "完成 3 次试炼神龛解锁",
        "royal" => "解锁无尽模式解锁",
        "ash" => "完成第 1 次转生解锁",
        "blood" => "在试炼塔到达第 5 波解锁",
        _ => "",
    };

    /// <summary>Refreshes unlocked appearance list from current save progress.</summary>
    public static void RefreshAppearances(SaveData d)
    {
        if (d == null) return;
        d.UnlockedAppearances ??= new List<string>();
        void U(string id) { if (!d.UnlockedAppearances.Contains(id)) d.UnlockedAppearances.Add(id); }
        if (d.MaxDepth >= 5) U("ember");
        if (d.DefeatedWarden || d.Chapter >= 2 || d.Achievements != null && d.Achievements.Contains("ach_boss_warden")) U("frost");
        if (d.Chapter >= 4 || d.Achievements != null && d.Achievements.Contains("ach_boss_overlord")) U("storm");
        if (d.AchievementProgress != null && d.AchievementProgress.TryGetValue("ach_trial_3", out int tr) && tr >= 3) U("venom");
        if (d.UnlockedEndless || d.EndingSeen) U("royal");
        if (d.Prestige >= 1) U("ash");
        if (d.RushBestWave >= 5) U("blood");
    }

    private static Gear BuildGear(SaveData data)
    {
        var g = new Gear
        {
            ClassId = string.IsNullOrEmpty(data?.ClassId) ? "warrior" : data.ClassId,
            WeaponKind = "none",
            WeaponScale = 1f,
            ArmorBase = "",
            HelmBase = "",
            OffhandBase = "",
            Cloth = C("#39496b"), ClothL = C("#566d96"), ClothD = C("#232d46"),
            Skin = C("#d8a078"), SkinL = C("#f2c49c"), SkinD = C("#9a6a50"),
            Metal = C("#9aa0b4"), MetalL = C("#e0e4f0"), MetalD = C("#5c6278"),
            Blade = C("#b8c0d0"), BladeL = C("#eef2ff"), BladeD = C("#707890"),
            Wood = C("#6b4a2e"), WoodL = C("#8f6a44"), WoodD = C("#3f2a1a"),
            Eye = C("#ffd45a"),
            Accent = C("#ffd45a"),
        };
        if (data == null) return g;

        // class base palette (used by hood / cloth tunic / sleeves when no armour overrides it)
        switch (g.ClassId)
        {
            case "mage":
                g.Cloth = C("#463a7c"); g.ClothL = C("#6e5cb8"); g.ClothD = C("#261f4a");
                g.Eye = C("#c58cff");
                break;
            case "hunter":
                g.Cloth = C("#2f4a3a"); g.ClothL = C("#4e7358"); g.ClothD = C("#1c2e24");
                g.Eye = C("#c8e070");
                break;
            default:
                g.Cloth = C("#39496b"); g.ClothL = C("#566d96"); g.ClothD = C("#232d46");
                g.Eye = C("#ffd45a");
                break;
        }

        // appearance theme (幻化): recolours cloak / trim / eye glow
        if (!string.IsNullOrEmpty(data.Appearance))
        {
            var (cl, cll, cld, eye) = AppearanceColors(data.Appearance);
            g.Cloth = cl; g.ClothL = cll; g.ClothD = cld; g.Eye = eye;
        }

        ItemInstance Get(string slot)
        {
            data.Equipment.TryGetValue(slot, out var it);
            return it;
        }

        // rarity accent: strongest worn rarity wins
        int bestRarity = 0;
        Color accent = g.Eye;
        foreach (var it in data.EquippedItems())
        {
            int r = (int)it.RarityEnum;
            if (r > bestRarity)
            {
                bestRarity = r;
                accent = it.RarityColor;
            }
        }
        if (bestRarity >= 1)
        {
            g.HasAccent = true;
            g.Accent = accent;
        }

        var weapon = Get("weapon");
        if (weapon != null)
        {
            switch (weapon.BaseId)
            {
                case "sword_short": g.WeaponKind = "sword"; g.WeaponScale = 0.82f; g.WeaponTier = 1; break;
                case "sword_long": g.WeaponKind = "sword"; g.WeaponScale = 1.0f; g.WeaponTier = 2; break;
                case "greatsword": g.WeaponKind = "greatsword"; g.WeaponScale = 1.12f; g.WeaponTier = 3; break;
                case "dagger": g.WeaponKind = "dagger"; g.WeaponScale = 0.75f; g.WeaponTier = 1; break;
                case "axe_hand": g.WeaponKind = "axe"; g.WeaponScale = 0.86f; g.WeaponTier = 1; break;
                case "axe_battle": g.WeaponKind = "axe"; g.WeaponScale = 1.08f; g.WeaponTier = 3; break;
                case "mace": g.WeaponKind = "mace"; g.WeaponScale = 0.92f; g.WeaponTier = 2; break;
                case "wand": g.WeaponKind = "wand"; g.WeaponScale = 0.95f; g.WeaponTier = 2; break;
                case "apprentice_wand": g.WeaponKind = "wand"; g.WeaponScale = 0.9f; g.WeaponTier = 1; break;
                case "short_bow": g.WeaponKind = "bow"; g.WeaponScale = 0.9f; g.WeaponTier = 1; break;
                case "long_bow": g.WeaponKind = "bow"; g.WeaponScale = 1.05f; g.WeaponTier = 2; break;
                case "javelin": g.WeaponKind = "spear"; g.WeaponScale = 0.8f; g.WeaponTier = 1; break;
                case "war_spear": g.WeaponKind = "spear"; g.WeaponScale = 1.05f; g.WeaponTier = 2; break;
                case "glaive": g.WeaponKind = "axe"; g.WeaponScale = 1.05f; g.WeaponTier = 2; break;
                default: g.WeaponKind = "sword"; g.WeaponScale = 1f; g.WeaponTier = 1; break;
            }
            if (g.WeaponTier >= 2)
            {
                g.Blade = C("#bcc4dc"); g.BladeL = C("#f2f6ff"); g.BladeD = C("#6e7894");
            }
            if (g.WeaponTier >= 3)
            {
                g.Blade = C("#aebcff"); g.BladeL = C("#e8f0ff"); g.BladeD = C("#5c6aa0");
            }
        }

        var offhand = Get("offhand");
        if (offhand != null) g.OffhandBase = offhand.BaseId;
        var armor = Get("armor");
        if (armor != null) g.ArmorBase = armor.BaseId;
        var helm = Get("helm");
        if (helm != null) g.HelmBase = helm.BaseId;
        g.HasBoots = Get("boots") != null;
        g.HasGloves = Get("gloves") != null;
        g.HasBelt = Get("belt") != null;

        switch (g.ArmorBase)
        {
            case "armor_leather":
                g.Armor = C("#7a5636"); g.ArmorL = C("#a67c4c"); g.ArmorD = C("#4b3421");
                break;
            case "armor_chain":
                g.Armor = C("#7e8698"); g.ArmorL = C("#b6bed2"); g.ArmorD = C("#4c5468");
                break;
            case "armor_plate":
                g.Armor = C("#9aa4bc"); g.ArmorL = C("#dfe6f8"); g.ArmorD = C("#59617a");
                break;
            default:
                g.Armor = g.Cloth; g.ArmorL = g.ClothL; g.ArmorD = g.ClothD;
                break;
        }

        // helmet palette
        switch (g.HelmBase)
        {
            case "helm_leather":
                g.Helm = C("#7a5636"); g.HelmL = C("#a67c4c"); g.HelmD = C("#4b3421");
                break;
            case "helm_iron":
                g.Helm = C("#9aa0b4"); g.HelmL = C("#e0e4f0"); g.HelmD = C("#5c6278");
                break;
            default:
                g.Helm = g.Cloth; g.HelmL = g.ClothL; g.HelmD = g.ClothD;
                break;
        }

        // boots / gloves
        if (g.HasBoots) { g.Boot = C("#5a4030"); g.BootL = C("#7c5c42"); }
        else { g.Boot = C("#33313f"); g.BootL = C("#46445a"); }
        if (g.HasGloves) { g.Glove = C("#7a5636"); g.GloveL = C("#a67c4c"); }
        else { g.Glove = g.Skin; g.GloveL = g.SkinL; }

        return g;
    }

    private static Color C(string hex) => Color.FromHtml(hex);
    private static Color Dark(Color c, float f) => new(Mathf.Clamp(c.R * f, 0f, 1f), Mathf.Clamp(c.G * f, 0f, 1f), Mathf.Clamp(c.B * f, 0f, 1f), c.A);
    private static Color Light(Color c, float f) => new(Mathf.Clamp(c.R * f, 0f, 1f), Mathf.Clamp(c.G * f, 0f, 1f), Mathf.Clamp(c.B * f, 0f, 1f), c.A);

    // ------------------------------------------------------------------ cache

    public static ImageTexture Get(SaveData data)
    {
        string sig = BuildSignature(data);
        if (Cache.TryGetValue(sig, out var tex)) return tex;
        tex = Build(data);
        if (Cache.Count >= 24) Cache.Clear();
        Cache[sig] = tex;
        return tex;
    }

    private static string BuildSignature(SaveData data)
    {
        if (data == null) return "none";
        string Slot(string s) => data.Equipment.TryGetValue(s, out var it) && it != null ? it.BaseId + ":" + it.Rarity : "-";
        // Every equipped slot participates in the rarity accent (rings / amulet / charm included),
        // so they must be part of the cache key or the generated sprite would go stale.
        var sb = new System.Text.StringBuilder();
        sb.Append(data.ClassId ?? "warrior").Append("|app=").Append(data.Appearance ?? "");
        foreach (var slot in SaveData.EquipSlots) sb.Append('|').Append(Slot(slot));
        return sb.ToString();
    }

    private static ImageTexture Build(SaveData data)
    {
        var gear = BuildGear(data);
        int w = TexCell * Cols, h = TexCell * Rows;
        var px = new Px(w, h);
        for (int dirn = 0; dirn < Rows; dirn++)
        {
            int row = dirn;
            for (int f = 0; f < 4; f++)
                DrawFrame(px, gear, dirn, "walk", f, f * TexCell, row * TexCell);
            for (int f = 0; f < 3; f++)
                DrawFrame(px, gear, dirn, "attack", f, (4 + f) * TexCell, row * TexCell);
        }
        var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, px.A);
        return ImageTexture.CreateFromImage(img);
    }

    // ------------------------------------------------------------------ frame drawing

    private static void DrawFrame(Px sheet, Gear g, int dirn, string pose, int frame, int ox, int oy)
    {
        var cell = new Px(TexCell, TexCell);
        var P = new Pen(cell);
        bool side = dirn == 2;
        int facing = dirn; // 0 down, 1 up, 2 side

        int bob = 0, liftL = 0, liftR = 0;
        int atk = -1;
        if (pose == "walk")
        {
            if (frame == 1) { bob = -1; liftL = 2; }
            else if (frame == 3) { bob = -1; liftR = 2; }
        }
        else
        {
            atk = frame;
            if (frame == 1) bob = 1;
        }

        int top = -20 + bob, bot = -8 + bob;

        // ---- legs ----
        if (side)
        {
            int fx = 2, bx = -2, fl = 0, bl = 0;
            if (pose == "walk")
            {
                if (frame == 1) { fx = 3; bx = -2; }
                else if (frame == 2) { fx = 2; bx = -1; }
                else if (frame == 3) { fx = 1; bx = -3; bl = 2; }
            }
            else if (pose == "attack")
            {
                fx = frame >= 1 ? 3 : 2;
                bx = frame >= 1 ? -3 : -2;
            }
            DrawLeg(P, g, bx, bl, bob);
            DrawLeg(P, g, fx, fl, bob);
        }
        else
        {
            DrawLeg(P, g, -3, liftL, bob);
            DrawLeg(P, g, 3, liftR, bob);
        }

        // ---- class back piece (hunter cloak) ----
        if (g.ClassId == "hunter")
        {
            int cx0 = side ? -7 : -7;
            P.Rect(cx0, top + 2, cx0 + 2, bot + 1, g.ClothD);
            P.Rect(cx0, top + 2, cx0, bot + 1, g.Cloth);
            P.Rect(cx0, bot + 1, cx0 + 2, bot + 2, g.ClothD);
        }

        // ---- torso ----
        DrawTorso(P, g, top, bot, side);

        // ---- pauldrons ----
        bool heavy = g.ArmorBase == "armor_chain" || g.ArmorBase == "armor_plate";
        if (heavy)
        {
            int pw = g.ArmorBase == "armor_plate" ? 8 : 7;
            int hw = 6;
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                int x0 = sgn * hw, x1 = sgn * pw;
                P.Rect(Math.Min(x0, x1), top - 1, Math.Max(x0, x1), top + 1, g.Armor);
                P.Rect(Math.Min(x0, x1), top - 1, Math.Max(x0, x1), top - 1, g.ArmorL);
                P.Rect(Math.Min(x0, x1), top + 1, Math.Max(x0, x1), top + 1, g.ArmorD);
                P.Put(sgn * pw, top, g.ArmorL);
            }
        }

        if (!heavy && g.ClassId == "warrior")
        {
            P.Rect(-7, top - 1, -5, top, C("#7a5636"));
            P.Rect(-7, top - 1, -7, top - 1, C("#a67c4c"));
            P.Rect(5, top - 1, 7, top, C("#7a5636"));
            P.Rect(7, top - 1, 7, top - 1, C("#a67c4c"));
        }

        // ---- back arm (non-weapon) ----
        int armDy = 0;
        if (pose == "walk") armDy = frame == 1 ? -1 : (frame == 3 ? 1 : 0);
        if (!side)
        {
            int ax = -8;
            Color sleeve = g.ClothD, sleeveL = g.Cloth;
            P.Rect(ax, top + 1 + armDy, ax + 2, -10 + bob + armDy, sleeve);
            P.VLine(ax, top + 1 + armDy, -10 + bob + armDy, sleeveL);
            P.Rect(ax, -9 + bob + armDy, ax + 2, -9 + bob + armDy, g.Glove);
        }

        // ---- offhand shield ----
        if (!string.IsNullOrEmpty(g.OffhandBase))
        {
            if (side)
            {
                float sx = -6, sy = -14 + bob;
                DrawShield(P, g, sx, sy, 3.2f, 5.2f);
            }
            else
            {
                float sx = -8, sy = -13 + bob;
                DrawShield(P, g, sx, sy, 3.6f, 6.0f);
            }
        }

        // ---- head ----
        int hy = -29 + bob;
        DrawHead(P, g, facing, hy);

        // ---- weapon arm + weapon ----
        float Swx = side ? 2 : 7;
        float Swy = top + 2;
        float hx = side ? 4 : 9, hy2 = -12 + bob;
        float tx = side ? 5 : 9, ty = (-26 + bob);
        if (atk == 0)
        {
            if (side) { hx = 1; hy2 = -18 + bob; tx = -11; ty = -27 + bob; }
            else { hx = 7; hy2 = -21 + bob; tx = -1; ty = -34 + bob; }
        }
        else if (atk == 1)
        {
            if (side) { hx = 3; hy2 = -14 + bob; tx = 21; ty = -13 + bob; }
            else { hx = 5; hy2 = -13 + bob; tx = 8; ty = 3; }
        }
        else if (atk == 2)
        {
            if (side) { hx = 3; hy2 = -12 + bob; tx = 17; ty = -4 + bob; }
            else { hx = 6; hy2 = -12 + bob; tx = 12; ty = 0; }
        }

        if (g.WeaponKind == "none")
        {
            // no weapon: normal hanging arm
            if (side)
            {
                P.Line(Swx, Swy, 4, -12 + bob, g.ClothD, 2);
                P.Line(Swx - 0.5f, Swy - 0.5f, 3.5f, -12 + bob, g.Cloth, 1);
                P.Rect(4, -12 + bob, 5, -11 + bob, g.Glove);
            }
            else
            {
                P.Rect(10, top + 1 + armDy, 12, -10 + bob + armDy, g.ClothD);
                P.VLine(10, top + 1 + armDy, -10 + bob + armDy, g.Cloth);
                P.Rect(10, -9 + bob + armDy, 12, -9 + bob + armDy, g.Glove);
            }
        }
        else
        {
            P.Line(Swx, Swy, hx, hy2, g.ClothD, 2);
            P.Line(Swx - 0.5f, Swy - 0.5f, hx - 0.5f, hy2 - 0.5f, g.Cloth, 1);

            // scale weapon reach around hand for short/long weapons
            float dxw = tx - hx, dyw = ty - hy2;
            float len = MathF.Sqrt(dxw * dxw + dyw * dyw);
            if (len > 0.01f)
            {
                tx = hx + dxw / len * (len * g.WeaponScale);
                ty = hy2 + dyw / len * (len * g.WeaponScale);
            }
            switch (g.WeaponKind)
            {
                case "sword": DrawBlade(P, g, hx, hy2, tx, ty, 2f, 2.6f); break;
                case "greatsword": DrawBlade(P, g, hx, hy2, tx, ty, 3f, 4.0f); break;
                case "dagger": DrawBlade(P, g, hx, hy2, tx, ty, 1.6f, 2.0f); break;
                case "axe": DrawAxe(P, g, hx, hy2, tx, ty); break;
                case "mace": DrawMace(P, g, hx, hy2, tx, ty); break;
                case "wand": DrawWand(P, g, hx, hy2, tx, ty); break;
                case "bow": DrawBow(P, g, hx, hy2, tx, ty); break;
                case "spear": DrawSpear(P, g, hx, hy2, tx, ty); break;
            }
            // hand on top of grip
            P.Rect(MathF.Round(hx), MathF.Round(hy2), MathF.Round(hx) + 1, MathF.Round(hy2) + 1, g.Glove);
            if (g.ClassId == "mage")
            {
                Color orb = g.HasAccent ? g.Accent : C("#b090ff");
                float orbX = hx + 4f;
                float orbY = hy2 - 7f + bob;
                P.Ell(orbX, orbY, 1.4f, 1.4f, orb);
                P.Put(orbX - 0.5f, orbY - 0.5f, C("#f2e8ff"));
            }
        }

        // ---- outline & blit ----
        cell.ShadeEdges();
        cell.Outline(new Color(0.055f, 0.04f, 0.086f, 1f));
        sheet.Blit(cell, ox, oy);
    }

    private static void DrawLeg(Pen P, Gear g, float xc, int lift, int bob)
    {
        float top = -8 + bob, bot = -lift;
        Color pants = g.ArmorBase != "" ? g.ArmorD : g.ClothD;
        Color pantsL = g.ArmorBase != "" ? g.Armor : g.Cloth;
        P.Rect(xc - 2, top, xc + 1, bot - 3, pants);
        P.Rect(xc - 2, top, xc - 2, bot - 3, pantsL);
        P.Rect(xc - 2, bot - 2, xc + 1, bot, g.Boot);
        P.Rect(xc - 2, bot - 2, xc - 1, bot - 1, g.BootL);
    }

    private static void DrawTorso(Pen P, Gear g, int top, int bot, bool side)
    {
        string style = g.ArmorBase switch
        {
            "armor_leather" => "leather",
            "armor_chain" => "chain",
            "armor_plate" => "plate",
            _ => "cloth",
        };
        if (style == "cloth")
        {
            P.Rect(-5, top, 5, bot, g.Cloth);
            P.Rect(-5, top, -4, bot, g.ClothL);
            P.Rect(4, top, 5, bot, g.ClothD);
            P.HLine(-4, 4, top, g.ClothL);
            if (!side) P.Rect(-1, top + 2, 1, bot - 1, g.ClothD);
            if (side) P.VLine(2, top + 2, bot - 2, g.ClothD);
        }
        else
        {
            P.Rect(-5, top, 5, bot, g.Armor);
            P.Rect(-5, top, -4, bot, g.ArmorL);
            P.Rect(4, top, 5, bot, g.ArmorD);
            P.HLine(-4, 4, bot, g.ArmorD);
            P.HLine(-5, 5, top, g.ArmorL);
            if (style == "leather")
            {
                if (!side) P.VLine(0, top + 2, bot - 1, g.ArmorD);
                if (side) P.VLine(2, top + 2, bot - 2, g.ArmorD);
            }
            else if (style == "chain")
            {
                for (int yy = top + 2; yy < bot; yy += 2)
                    for (int xx = -4 + ((yy / 2) & 1); xx <= 4; xx += 2)
                        if (xx != 0) P.Put(xx, yy, g.ArmorL);
                if (side) P.VLine(2, top + 2, bot - 2, g.ArmorD);
            }
            else // plate
            {
                P.HLine(-3, 3, top + 2, g.ArmorL);
                if (!side)
                {
                    P.VLine(0, top + 1, bot - 1, g.ArmorD);
                    if (g.HasAccent)
                    {
                        P.Put(-2, top + 4, g.Accent);
                        P.Put(2, top + 4, g.Accent);
                        P.Put(0, top + 5, g.Accent);
                    }
                    else
                    {
                        P.Put(-2, top + 4, g.ArmorL);
                        P.Put(2, top + 4, g.ArmorL);
                    }
                }
                else
                {
                    P.VLine(2, top + 2, bot - 2, g.ArmorD);
                }
            }
        }
        // belt
        P.Rect(-5, bot - 2, 5, bot - 1, g.HasBelt ? (g.HasAccent ? g.Accent : g.Wood) : Dark(g.Cloth, 0.7f));
        P.Rect(-1, bot - 2, 1, bot - 1, g.MetalL);
        // ---- class-specific details ----
        if (g.ClassId == "mage" && style == "cloth" && !side)
        {
            // long robe skirt
            for (int yy = bot + 1; yy <= -1; yy++)
            {
                int half = 5 + Math.Min(2, (yy - bot) / 2);
                P.HLine(-half, half, yy, g.Cloth);
                P.Put(-half, yy, g.ClothL);
                P.Put(half, yy, g.ClothD);
            }
            P.HLine(-7, 7, -1, g.ClothD);
            P.Put(0, -1, g.HasAccent ? g.Accent : g.ClothL);
        }
        else if (g.ClassId == "mage" && style == "cloth" && side)
        {
            for (int yy = bot + 1; yy <= -1; yy++)
            {
                int half = 4 + Math.Min(2, (yy - bot) / 2);
                P.HLine(-half, half + 1, yy, g.Cloth);
                P.Put(half + 1, yy, g.ClothD);
            }
            P.HLine(-6, 7, -1, g.ClothD);
        }
        if (g.ClassId == "hunter")
        {
            // quiver strap + arrow fletching over the shoulder
            P.Line(-4, top + 2, 4, bot - 3, C("#5a4030"), 1);
            P.Rect(-5, top, -3, top + 3, C("#5a4030"));
            P.Put(-4, top, g.HasAccent ? g.Accent : C("#d8c070"));
            P.Put(-4, top + 1, C("#a08050"));
        }
    }

    private static void DrawShield(Pen P, Gear g, float sx, float sy, float rx, float ry)
    {
        bool iron = g.OffhandBase == "shield_iron";
        Color body = iron ? g.Metal : g.Wood;
        Color rim = iron ? g.MetalL : g.MetalD;
        P.Ell(sx, sy, rx, ry, body);
        P.EllOutline(sx, sy, rx, ry, rim);
        if (iron)
        {
            P.EllOutline(sx, sy, rx - 1f, ry - 1f, g.MetalD);
            P.Ell(sx, sy, 1.2f, 1.3f, g.HasAccent ? g.Accent : g.MetalL);
            P.Put(MathF.Round(sx - 1), MathF.Round(sy - ry * 0.6f), g.MetalL);
        }
        else
        {
            P.EllOutline(sx, sy, rx - 0.9f, ry - 1.0f, g.WoodD);
            P.Ell(sx, sy, 1.1f, 1.2f, g.Metal);
            P.Put(MathF.Round(sx - 1), MathF.Round(sy - ry * 0.6f), g.MetalL);
            P.Put(MathF.Round(sx - 2), MathF.Round(sy - ry * 0.3f), g.WoodL);
        }
    }

    private static void DrawHead(Pen P, Gear g, int facing, int hy)
    {
        Color face = new Color(0.055f, 0.04f, 0.08f, 1f);
        if (g.HelmBase == "")
        {
            // hood (default hero identity)
            for (int k = 0; k <= 1; k++)
            {
                int x0 = k == 0 ? -3 : -4, x1 = k == 0 ? 3 : 4;
                P.HLine(x0, x1, hy + k, g.Helm);
            }
            for (int k = 2; k <= 9; k++) P.HLine(-5, 5, hy + k, g.Helm);
            P.HLine(-4, 4, hy + 10, g.Helm);
            for (int yy = hy + 2; yy <= hy + 9; yy++)
            {
                P.Put(-5, yy, g.HelmL);
                P.Put(5, yy, g.HelmD);
                P.Put(4, yy, g.HelmD);
            }
            P.HLine(-2, 1, hy, g.HelmL);
            P.HLine(-3, 0, hy + 1, g.HelmL);
            if (g.ClassId == "mage") P.Put(0, hy - 2, g.ClothL); // pointed hood tip
            if (g.ClassId == "hunter")
            {
                Color feather = g.HasAccent ? g.Accent : C("#d8c070");
                P.Line(2, hy - 1, 5, hy - 3, feather, 1);
                P.Put(5, hy - 3, Light(feather, 1.2f));
            }
            if (facing == 0)
            {
                P.Rect(-3, hy + 3, 3, hy + 9, face);
                P.Put(-2, hy + 6, g.Eye); P.Put(-1, hy + 6, g.Eye);
                P.Put(1, hy + 6, g.Eye); P.Put(2, hy + 6, g.Eye);
                P.VLine(-4, hy + 3, hy + 9, g.HelmL);
            }
            else if (facing == 1)
            {
                P.VLine(0, hy + 2, hy + 9, g.HelmD);
                P.VLine(-1, hy + 3, hy + 8, g.HelmL);
            }
            else
            {
                P.Rect(1, hy + 3, 4, hy + 9, face);
                P.Put(2, hy + 6, g.Eye); P.Put(3, hy + 6, g.Eye);
                P.VLine(0, hy + 3, hy + 9, g.HelmL);
            }
            return;
        }

        // bare head (under helmets)
        P.Rect(-4, hy + 2, 4, hy + 9, g.Skin);
        P.HLine(-3, 3, hy + 1, g.Skin);
        P.Rect(-4, hy + 2, -3, hy + 8, g.SkinL);
        P.Rect(3, hy + 3, 4, hy + 9, g.SkinD);
        P.Rect(-4, hy, 4, hy + 2, Dark(g.Skin, 0.55f)); // hair
        if (facing == 0)
        {
            P.Rect(-3, hy + 5, -2, hy + 5, face); P.Rect(1, hy + 5, 2, hy + 5, face);
            P.Put(-2, hy + 5, g.Eye); P.Put(2, hy + 5, g.Eye);
            P.HLine(-1, 1, hy + 8, Dark(g.Skin, 0.7f));
        }
        else if (facing == 2)
        {
            P.Rect(1, hy + 5, 3, hy + 5, face);
            P.Put(3, hy + 5, g.Eye);
            P.HLine(1, 3, hy + 8, Dark(g.Skin, 0.7f));
        }

        if (g.HelmBase == "helm_leather")
        {
            // leather cap with brim
            P.HLine(-4, 4, hy, g.Helm);
            for (int yy = hy + 1; yy <= hy + 5; yy++) P.HLine(-5, 5, yy, g.Helm);
            P.HLine(-5, 5, hy + 5, g.HelmD);
            P.HLine(-5, 5, hy + 6, Dark(g.Helm, 0.8f));
            P.HLine(-3, 2, hy, g.HelmL);
            P.Put(-5, hy + 1, g.HelmL); P.Put(-5, hy + 2, g.HelmL);
            P.Put(5, hy + 2, g.HelmD); P.Put(5, hy + 4, g.HelmD);
            P.Rect(-1, hy - 1, 0, hy + 4, g.HelmD);
            if (g.HasAccent) P.Put(0, hy - 1, g.Accent);
        }
        else // helm_iron
        {
            P.HLine(-3, 3, hy, g.Helm);
            for (int yy = hy + 1; yy <= hy + 7; yy++) P.HLine(-5, 5, yy, g.Helm);
            P.HLine(-4, 4, hy + 8, g.HelmD);
            P.Rect(-4, hy + 9, 4, hy + 10, g.HelmD);
            P.HLine(-2, 1, hy, g.HelmL);
            for (int yy = hy + 1; yy <= hy + 6; yy++)
            {
                P.Put(-5, yy, g.HelmL); P.Put(-4, yy, g.HelmL);
                P.Put(5, yy, g.HelmD); P.Put(4, yy, g.HelmD);
            }
            // crest in rarity accent (or trim)
            Color crest = g.HasAccent ? g.Accent : g.HelmD;
            P.Rect(-1, hy - 2, 0, hy + 5, crest);
            P.Put(-1, hy - 2, Light(crest, 1.25f));
            if (facing == 0)
            {
                P.Rect(-4, hy + 4, 4, hy + 6, face);
                P.Rect(-3, hy + 4, -2, hy + 4, g.Eye); P.Rect(2, hy + 4, 3, hy + 4, g.Eye);
                P.Rect(-2, hy + 5, -1, hy + 5, g.Eye); P.Rect(1, hy + 5, 2, hy + 5, g.Eye);
                P.VLine(0, hy + 6, hy + 10, g.HelmD);
                P.Put(-3, hy + 8, face); P.Put(3, hy + 8, face);
            }
            else if (facing == 1)
            {
                P.VLine(0, hy + 1, hy + 10, g.HelmD);
                P.Put(-2, hy + 7, g.HelmL);
                P.Put(2, hy + 7, g.HelmD);
            }
            else
            {
                P.Rect(1, hy + 4, 4, hy + 6, face);
                P.Rect(2, hy + 4, 3, hy + 4, g.Eye);
                P.Rect(2, hy + 5, 3, hy + 5, g.Eye);
                P.VLine(0, hy + 6, hy + 10, g.HelmD);
                P.Put(3, hy + 8, face);
            }
        }
    }

    private static void DrawBlade(Pen P, Gear g, float hx, float hy, float tx, float ty, float bladeW, float guard)
    {
        float dx = tx - hx, dy = ty - hy;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;
        float ux = dx / len, uy = dy / len;
        float px = -uy, py = ux;

        P.Line(hx + ux * 2, hy + uy * 2, tx, ty, g.Blade, (int)MathF.Round(bladeW));
        P.Line(hx + ux * 2 - px * 0.5f, hy + uy * 2 - py * 0.5f, tx - px * 0.5f, ty - py * 0.5f, g.BladeL, 1);
        P.Line(hx + ux * 2 + px * 0.9f, hy + uy * 2 + py * 0.9f, tx + px * 0.9f, ty + py * 0.9f, g.BladeD, 1);
        P.Put(tx, ty, g.BladeL);
        // crossguard
        P.Line(hx - px * guard, hy - py * guard, hx + px * guard, hy + py * guard, g.MetalL, 1);
        // grip & pommel
        P.Line(hx - ux * 0.5f, hy - uy * 0.5f, hx - ux * 3.2f, hy - uy * 3.2f, g.WoodD, 1);
        P.Put(hx - ux * 3.6f, hy - uy * 3.6f, g.HasAccent ? g.Accent : g.MetalL);
    }

    private static void DrawAxe(Pen P, Gear g, float hx, float hy, float tx, float ty)
    {
        float dx = tx - hx, dy = ty - hy;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;
        float ux = dx / len, uy = dy / len;
        float px = -uy, py = ux;
        P.Line(hx - ux * 3, hy - uy * 3, hx + ux * (len - 2), hy + uy * (len - 2), g.Wood, 2);
        P.Line(hx - ux * 3, hy - uy * 3, hx + ux * (len - 2), hy + uy * (len - 2), g.WoodL, 1);
        float ax = hx + ux * (len - 4), ay = hy + uy * (len - 4);
        float tipx = ax + px * 5, tipy = ay + py * 5;
        P.Line(ax - ux * 1.5f, ay - uy * 1.5f, ax + ux * 3f, ay + uy * 3f, g.Metal, 2);
        P.Line(ax - ux * 1.5f, ay - uy * 1.5f, ax + ux * 3f, ay + uy * 3f, g.MetalL, 1);
        P.Line(ax + ux * 2.5f, ay + uy * 2.5f, tipx + ux * 2.4f, tipy + uy * 2.4f, g.Metal, 2);
        P.Line(tipx + ux * 2.6f, tipy + uy * 2.6f, tipx - ux * 1.2f, tipy - uy * 1.2f, g.MetalL, 1);
        P.Line(ax - ux * 1.0f, ay - uy * 1.0f, ax + ux * 2.6f, ay + uy * 2.6f, g.MetalD, 1);
        P.Put(hx - ux * 3.4f, hy - uy * 3.4f, g.HasAccent ? g.Accent : g.MetalL);
    }

    private static void DrawMace(Pen P, Gear g, float hx, float hy, float tx, float ty)
    {
        float dx = tx - hx, dy = ty - hy;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;
        float ux = dx / len, uy = dy / len;
        P.Line(hx - ux * 3, hy - uy * 3, tx, ty, g.Wood, 2);
        P.Line(hx - ux * 3, hy - uy * 3, tx, ty, g.WoodL, 1);
        P.Ell(tx, ty, 2.2f, 2.2f, g.Metal);
        P.Ell(tx - 0.5f, ty - 0.5f, 1.1f, 1.1f, g.MetalL);
        P.Put(tx - ux * 2.8f, ty - uy * 2.8f, g.MetalL);
        P.Put(tx + ux * 2.6f, ty + uy * 2.6f, g.MetalD);
        P.Put(tx, ty - 2.6f, g.MetalL);
        P.Put(tx, ty + 2.6f, g.MetalD);
        P.Put(hx - ux * 3.4f, hy - uy * 3.4f, g.HasAccent ? g.Accent : g.MetalL);
    }

    private static void DrawWand(Pen P, Gear g, float hx, float hy, float tx, float ty)
    {
        float dx = tx - hx, dy = ty - hy;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;
        float ux = dx / len, uy = dy / len;
        P.Line(hx - ux * 3, hy - uy * 3, tx, ty, g.Wood, 2);
        P.Line(hx - ux * 3, hy - uy * 3, tx, ty, g.WoodL, 1);
        Color orb = g.HasAccent ? g.Accent : g.Eye;
        P.Ell(tx, ty, 2.2f, 2.2f, orb);
        P.Ell(tx - 0.4f, ty - 0.4f, 1.0f, 1.0f, Light(orb, 1.4f));
        P.Put(tx - 2.4f, ty + 1f, g.MetalD);
        P.Put(tx + 2.4f, ty + 1f, g.MetalD);
        P.Put(tx, ty - 2.6f, g.MetalD);
    }

    private static void DrawBow(Pen P, Gear g, float hx, float hy, float tx, float ty)
    {
        float dx = tx - hx, dy = ty - hy;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;
        float ux = dx / len, uy = dy / len;
        float px = -uy, py = ux;
        // bow limbs curve around the hand
        Vector2 mid = new Vector2(hx, hy) + new Vector2(ux, uy) * len * 0.35f;
        Vector2 top = new Vector2(hx, hy) + new Vector2(ux, uy) * len * 0.8f + new Vector2(px, py) * 4f;
        Vector2 bot = new Vector2(hx, hy) + new Vector2(ux, uy) * len * 0.8f - new Vector2(px, py) * 4f;
        P.Line(mid.X, mid.Y, top.X, top.Y, g.Wood, 2);
        P.Line(mid.X, mid.Y, top.X, top.Y, g.WoodL, 1);
        P.Line(mid.X, mid.Y, bot.X, bot.Y, g.Wood, 2);
        P.Line(top.X, top.Y, bot.X, bot.Y, C("#c8ccd8"), 1);
        P.Put(top.X, top.Y, g.HasAccent ? g.Accent : g.MetalL);
        P.Put(bot.X, bot.Y, g.HasAccent ? g.Accent : g.MetalL);
    }

    private static void DrawSpear(Pen P, Gear g, float hx, float hy, float tx, float ty)
    {
        float dx = tx - hx, dy = ty - hy;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 0.001f) return;
        float ux = dx / len, uy = dy / len;
        P.Line(hx - ux * 4f, hy - uy * 4f, tx - ux * 4f, ty - uy * 4f, g.Wood, 1);
        P.Line(hx, hy, tx, ty, g.Blade, 1);
        P.Line(hx, hy, tx, ty, g.BladeL, 1);
        P.Put(tx, ty, g.HasAccent ? g.Accent : g.BladeL);
    }

    // ------------------------------------------------------------------ pixel helpers

    private sealed class Pen
    {
        private readonly Px _c;
        public Pen(Px c) { _c = c; }
        private static int X(float v) => 16 * Hi + (int)MathF.Round(v * Hi);
        private static int Y(float v) => 30 * Hi + (int)MathF.Round(v * Hi);
        /// <summary>Stroke widths stay fine at 2x: thick=1 remains a 1px hairline.</summary>
        private static int Thick(int thick) => thick <= 1 ? 1 : Mathf.Max(2, Mathf.RoundToInt(thick * 1.35f));
        public void Put(float x, float y, Color col) => _c.Put(X(x), Y(y), col);
        public void Rect(float x0, float y0, float x1, float y1, Color col) => _c.Rect(X(x0), Y(y0), X(x1), Y(y1), col);
        public void HLine(float x0, float x1, float y, Color col) => _c.HLine(X(x0), X(x1), Y(y), col);
        public void VLine(float x, float y0, float y1, Color col) => _c.VLine(X(x), Y(y0), Y(y1), col);
        public void Line(float x0, float y0, float x1, float y1, Color col, int thick = 1) => _c.Line(X(x0), Y(y0), X(x1), Y(y1), col, Thick(thick));
        public void Ell(float cx, float cy, float rx, float ry, Color col) => _c.Ell(X(cx), Y(cy), rx * Hi, ry * Hi, col);
        public void EllOutline(float cx, float cy, float rx, float ry, Color col) => _c.EllOutline(X(cx), Y(cy), rx * Hi, ry * Hi, col);
    }

    private sealed class Px
    {
        public readonly int W, H;
        public readonly byte[] A;

        public Px(int w, int h)
        {
            W = w; H = h; A = new byte[w * h * 4];
        }

        private static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        public void Put(int x, int y, Color col)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            int i = (y * W + x) * 4;
            int sa = B(col.A);
            if (sa <= 0) return;
            if (sa >= 255 || A[i + 3] == 0)
            {
                A[i] = B(col.R); A[i + 1] = B(col.G); A[i + 2] = B(col.B); A[i + 3] = (byte)sa;
                return;
            }
            // simple alpha blend over existing pixel
            float a = sa / 255f;
            A[i] = (byte)(A[i] * (1 - a) + B(col.R) * a);
            A[i + 1] = (byte)(A[i + 1] * (1 - a) + B(col.G) * a);
            A[i + 2] = (byte)(A[i + 2] * (1 - a) + B(col.B) * a);
            A[i + 3] = (byte)Mathf.Min(255, A[i + 3] + sa);
        }

        public void Rect(int x0, int y0, int x1, int y1, Color col)
        {
            if (x0 > x1) (x0, x1) = (x1, x0);
            if (y0 > y1) (y0, y1) = (y1, y0);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    Put(x, y, col);
        }

        public void HLine(int x0, int x1, int y, Color col)
        {
            if (x0 > x1) (x0, x1) = (x1, x0);
            for (int x = x0; x <= x1; x++) Put(x, y, col);
        }

        public void VLine(int x, int y0, int y1, Color col)
        {
            if (y0 > y1) (y0, y1) = (y1, y0);
            for (int y = y0; y <= y1; y++) Put(x, y, col);
        }

        public void Line(int x0, int y0, int x1, int y1, Color col, int thick = 1)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            while (true)
            {
                if (thick <= 1) Put(x0, y0, col);
                else
                {
                    int r = (thick - 1) / 2;
                    Rect(x0 - r, y0 - r, x0 - r + thick - 1, y0 - r + thick - 1, col);
                }
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        public void Ell(float cx, float cy, float rx, float ry, Color col)
        {
            int x0 = (int)MathF.Floor(cx - rx), x1 = (int)MathF.Ceiling(cx + rx);
            int y0 = (int)MathF.Floor(cy - ry), y1 = (int)MathF.Ceiling(cy + ry);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = (x - cx) / MathF.Max(rx, 0.01f), v = (y - cy) / MathF.Max(ry, 0.01f);
                    if (u * u + v * v <= 1.0f) Put(x, y, col);
                }
        }

        public void EllOutline(float cx, float cy, float rx, float ry, Color col)
        {
            int x0 = (int)MathF.Floor(cx - rx), x1 = (int)MathF.Ceiling(cx + rx);
            int y0 = (int)MathF.Floor(cy - ry), y1 = (int)MathF.Ceiling(cy + ry);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u1 = (x - cx) / MathF.Max(rx, 0.01f), v1 = (y - cy) / MathF.Max(ry, 0.01f);
                    float u2 = (x - cx) / MathF.Max(rx - 1f, 0.01f), v2 = (y - cy) / MathF.Max(ry - 1f, 0.01f);
                    if (u1 * u1 + v1 * v1 <= 1.0f && u2 * u2 + v2 * v2 > 1.0f) Put(x, y, col);
                }
        }

        /// <summary>
        /// Native-2x rim shading: a 1px light rim on top/left silhouette edges, a 1px shadow rim on
        /// bottom/right edges, and sparse woven 1px speckles inside flat fills.
        /// </summary>
        public void ShadeEdges()
        {
            var copy = (byte[])A.Clone();
            bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && copy[(y * W + x) * 4 + 3] > 128;
            var mul = new float[W * H];
            for (int i = 0; i < mul.Length; i++) mul[i] = 1f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!Opaque(x, y)) continue;
                    float m = 1f;
                    bool up = Opaque(x, y - 1), dn = Opaque(x, y + 1), lf = Opaque(x - 1, y), rt = Opaque(x + 1, y);
                    if (!up) m += 0.16f;
                    if (!lf) m += 0.07f;
                    if (!dn) m -= 0.20f;
                    if (!rt) m -= 0.10f;
                    if (m == 1f && up && dn && lf && rt)
                    {
                        int h = (x * 7 + y * 13 + (x / 3) * 5) & 63;
                        if (h == 0) m = 0.93f;
                        else if (h == 21) m = 1.06f;
                    }
                    mul[y * W + x] = m;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float m = mul[y * W + x];
                    if (m == 1f || copy[(y * W + x) * 4 + 3] <= 128) continue;
                    int i = (y * W + x) * 4;
                    A[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(A[i] * m), 0, 255);
                    A[i + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(A[i + 1] * m), 0, 255);
                    A[i + 2] = (byte)Mathf.Clamp(Mathf.RoundToInt(A[i + 2] * m), 0, 255);
                }
        }

        /// <summary>Adds a 1px opaque silhouette outline around filled pixels.</summary>
        public void Outline(Color col)
        {
            var copy = (byte[])A.Clone();
            bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && copy[(y * W + x) * 4 + 3] > 128;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (Opaque(x, y)) continue;
                    if (!(Opaque(x - 1, y) || Opaque(x + 1, y) || Opaque(x, y - 1) || Opaque(x, y + 1))) continue;
                    Put(x, y, col);
                }
        }

        public void Blit(Px src, int ox, int oy)
        {
            for (int y = 0; y < src.H; y++)
                for (int x = 0; x < src.W; x++)
                {
                    int si = (y * src.W + x) * 4;
                    if (src.A[si + 3] == 0) continue;
                    int tx = ox + x, ty = oy + y;
                    if (tx < 0 || ty < 0 || tx >= W || ty >= H) continue;
                    int di = (ty * W + tx) * 4;
                    A[di] = src.A[si]; A[di + 1] = src.A[si + 1]; A[di + 2] = src.A[si + 2]; A[di + 3] = src.A[si + 3];
                }
        }
    }
}
