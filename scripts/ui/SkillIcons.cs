using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Runtime-generated 48x48 pixel icons for all 90 skills (displayed at 24px logical = 1:1 at 720p).
/// Each icon combines the skill's tree colour, damage-type colour, kind (active/passive/aura/summon)
/// and effect motif, plus a deterministic per-skill variation so every skill has its own distinct icon.
/// Drawing code works in a logical 24-unit grid that is rasterised at 2x with fine strokes.
/// </summary>
public static class SkillIcons
{
    private const int S = 48;
    private const int K = 2;
    private static readonly Dictionary<string, ImageTexture> Cache = new();
    private static readonly Dictionary<string, Texture2D> SmallCache = new();

    public static void ClearCache()
    {
        Cache.Clear();
        SmallCache.Clear();
    }

    public static Texture2D Get(SkillDef def)
    {
        if (def == null) return UiKit.Tex("ui/skill_passive.png");
        if (Cache.TryGetValue(def.Id, out var tex)) return tex;
        tex = Build(def);
        if (Cache.Count > 160) Cache.Clear();
        Cache[def.Id] = tex;
        return tex;
    }

    /// <summary>40x40 variant for the 20px logical skill-tree rows (1:1 screen pixels at 720p, no nearest-neighbour loss).</summary>
    public static Texture2D GetSmall(SkillDef def)
    {
        if (def == null) return UiKit.Tex("ui/skill_passive.png");
        if (SmallCache.TryGetValue(def.Id, out var tex)) return tex;
        var big = Get(def);
        var img = big.GetImage();
        if (img != null && !img.IsEmpty())
        {
            img.Resize(40, 40, Image.Interpolation.Lanczos);
            tex = ImageTexture.CreateFromImage(img);
        }
        else
        {
            tex = big;
        }
        if (SmallCache.Count > 160) SmallCache.Clear();
        SmallCache[def.Id] = tex;
        return tex;
    }

    private static Color C(string hex) => Color.FromHtml(hex);
    private static Color Fade(Color c, float a) => new(c.R, c.G, c.B, a);
    private static Color Mix(Color a, Color b, float t) =>
        new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);

    private static int HashId(string id)
    {
        unchecked
        {
            uint h = 2166136261;
            if (id != null)
                foreach (char ch in id) { h ^= ch; h *= 16777619; }
            return (int)(h & 0x7fffffff);
        }
    }

    private static void Hp(Image img, int x, int y, Color c)
    {
        if (x >= 0 && y >= 0 && x < S && y < S) img.SetPixel(x, y, c);
    }

    private static void Fill(Image img, int x0, int y0, int x1, int y1, Color c)
    {
        x0 = Mathf.Max(0, x0 * K); y0 = Mathf.Max(0, y0 * K);
        x1 = Mathf.Min(S - 1, x1 * K + K - 1); y1 = Mathf.Min(S - 1, y1 * K + K - 1);
        if (x1 < x0 || y1 < y0) return;
        img.FillRect(new Rect2I(x0, y0, x1 - x0 + 1, y1 - y0 + 1), c);
    }

    private static void Px(Image img, int x, int y, Color c)
    {
        int hx = x * K, hy = y * K;
        for (int dy = 0; dy < K; dy++)
            for (int dx = 0; dx < K; dx++)
                Hp(img, hx + dx, hy + dy, c);
    }

    private static void Line(Image img, float x0, float y0, float x1, float y1, Color c, int thick = 1)
    {
        float ax = x0 * K, ay = y0 * K, bx = x1 * K, by = y1 * K;
        int st = thick <= 1 ? 1 : Mathf.Max(2, Mathf.RoundToInt(thick * 1.5f));
        float dx = bx - ax, dy = by - ay;
        float len = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
        int steps = Mathf.Max(1, Mathf.CeilToInt(len / 0.4f));
        int half = (st - 1) / 2;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            int hx = Mathf.RoundToInt(ax + dx * t);
            int hy = Mathf.RoundToInt(ay + dy * t);
            for (int oy = 0; oy < st; oy++)
                for (int ox = 0; ox < st; ox++)
                    Hp(img, hx - half + ox, hy - half + oy, c);
        }
    }

    private static void Disc(Image img, float cx, float cy, float r, Color c)
    {
        float hcx = cx * K, hcy = cy * K, hr = r * K;
        int x0 = (int)MathF.Floor(hcx - hr), x1 = (int)MathF.Ceiling(hcx + hr);
        int y0 = (int)MathF.Floor(hcy - hr), y1 = (int)MathF.Ceiling(hcy + hr);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - hcx, dy = y - hcy;
                if (dx * dx + dy * dy <= hr * hr) Hp(img, x, y, c);
            }
    }

    private static void Ring(Image img, float cx, float cy, float r, float thick, Color c)
    {
        float hcx = cx * K, hcy = cy * K, hr = r * K, ht = Mathf.Max(1.3f, thick * 1.45f);
        int x0 = (int)MathF.Floor(hcx - hr - 1), x1 = (int)MathF.Ceiling(hcx + hr + 1);
        int y0 = (int)MathF.Floor(hcy - hr - 1), y1 = (int)MathF.Ceiling(hcy + hr + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - hcx, dy = y - hcy;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d <= hr && d >= hr - ht) Hp(img, x, y, c);
            }
    }

    private static ImageTexture Build(SkillDef def)
    {
        var img = Image.CreateEmpty(S, S, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));

        // palette
        Color treeCol = C("#c8a860");
        if (DataRegistry.ClassMap.TryGetValue(def.ClassId ?? "", out var cls))
            treeCol = C(cls.TreeColor(def.Tree));
        var dtype = Combat.ParseType(def.DamageType);
        Color elem = dtype == DamageType.Physical ? C("#e8dcc0") : Combat.TypeColor(dtype);
        if (string.IsNullOrEmpty(def.DamageType) || def.Kind != "active" && def.Kind != "summon")
            elem = treeCol;
        int hash = HashId(def.Id);
        Color bg = new Color(0.075f, 0.06f, 0.11f, 0.98f);
        Color bgHi = new Color(treeCol.R * 0.22f + 0.04f, treeCol.G * 0.22f + 0.04f, treeCol.B * 0.22f + 0.05f, 0.98f);

        // rounded dark background + tree border
        Fill(img, 2, 1, 21, 22, bg);
        Fill(img, 1, 2, 22, 21, bg);
        Fill(img, 3, 3, 20, 20, bgHi);
        // inner vignette
        Fill(img, 4, 4, 19, 19, bg);
        // soft elemental spotlight behind the motif + glass sheen so the glyph pops (hi-res smooth falloff)
        for (int y = 8; y <= 39; y++)
            for (int x = 8; x <= 39; x++)
            {
                float dx = x - 23.5f, dy = y - 23.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 19.2f;
                if (d < 1f) img.SetPixel(x, y, Mix(img.GetPixel(x, y), elem, 0.26f * (1f - d)));
            }
        // crisp 1px inner bevel + top-left glass glint
        Line(img, 3, 3, 20, 3, Fade(treeCol, 0.30f), 1);
        Line(img, 3, 3, 3, 20, Fade(treeCol, 0.24f), 1);
        for (int i = 0; i < 6; i++)
            Hp(img, 7 + i, 7, Mix(img.GetPixel(7 + i, 7), Colors.White, 0.4f - i * 0.06f));
        for (int i = 0; i < 4; i++)
            Hp(img, 7, 8 + i, Mix(img.GetPixel(7, 8 + i), Colors.White, 0.32f - i * 0.06f));
        Color border = Fade(treeCol, 0.9f);
        Line(img, 2, 1, 21, 1, border);
        Line(img, 2, 22, 21, 22, border);
        Line(img, 1, 2, 1, 21, border);
        Line(img, 22, 2, 22, 21, border);
        Px(img, 2, 1, bg); Px(img, 21, 1, bg); Px(img, 2, 22, bg); Px(img, 21, 22, bg); Px(img, 1, 2, bg); Px(img, 22, 2, bg); Px(img, 1, 21, bg); Px(img, 22, 21, bg);

        Color dark = new Color(0.03f, 0.02f, 0.05f, 1f);
        Color bright = elem.Lightened(0.35f);

        string kind = def.Kind ?? "active";
        string eff = def.Effect ?? "";

        if (kind == "passive")
        {
            bool mastery = def.PassiveWeapon != null && def.PassiveWeapon.Count > 0;
            if (mastery)
            {
                // weapon mastery: weapon glyph in metal color
                Color metal = C("#c8ccd8");
                string wt = "";
                foreach (var k in def.PassiveWeapon.Keys) { wt = k; break; }
                if (wt == "bow")
                {
                    Line(img, 8, 5, 8, 18, C("#b08a50"), 2);
                    Line(img, 8, 5, 14, 8, metal, 1); Line(img, 14, 8, 16, 12, metal, 1); Line(img, 16, 12, 14, 17, metal, 1); Line(img, 14, 17, 8, 18, metal, 1);
                    Line(img, 8, 6, 8, 17, C("#d8d0b8"), 1);
                }
                else if (wt == "wand" || wt == "dagger")
                {
                    Line(img, 7, 18, 16, 6, wt == "wand" ? C("#b08a50") : metal, 2);
                    Disc(img, 16.5f, 5.5f, 2.2f, treeCol);
                    Px(img, 6, 19, C("#d8c070"));
                }
                else if (wt == "mace" || wt == "polearm" || wt == "javelin")
                {
                    Line(img, 6, 18, 15, 8, C("#b08a50"), 2);
                    Disc(img, 16f, 7f, 3f, metal);
                    Disc(img, 15f, 6f, 1.2f, bright);
                    Px(img, 18, 9, dark);
                }
                else
                {
                    // sword / axe
                    Line(img, 6, 18, 17, 6, metal, 2);
                    Line(img, 7, 17, 16, 6, bright, 1);
                    Line(img, 6, 11, 12, 16, C("#e0c060"), 1);
                    Px(img, 5, 19, C("#e0c060"));
                }
            }
            else
            {
                // passive: shield / diamond + stat pips
                Vector2[] dia = { new(12, 4), new(19, 12), new(12, 20), new(5, 12) };
                for (int i = 0; i < 4; i++)
                {
                    var a = dia[i]; var b = dia[(i + 1) % 4];
                    Line(img, (int)a.X, (int)a.Y, (int)b.X, (int)b.Y, treeCol, 2);
                }
                Disc(img, 12, 12, 3.2f, treeCol.Darkened(0.35f));
                Disc(img, 11.2f, 11.2f, 1.4f, bright);
                Px(img, 12, 12, bright);
            }
        }
        else if (kind == "aura")
        {
            // concentric pulsing rings
            Ring(img, 12, 12, 8.5f, 1.4f, Fade(treeCol, 0.55f));
            Ring(img, 12, 12, 5.6f, 1.6f, treeCol);
            Disc(img, 12, 12, 2.2f, bright);
            for (int i = 0; i < 4; i++)
            {
                float a = (hash % 7) * 0.3f + i * Mathf.Pi * 0.5f + 0.4f;
                Px(img, (int)Mathf.Round(12 + Mathf.Cos(a) * 7f), (int)Mathf.Round(12 + Mathf.Sin(a) * 7f), bright);
            }
        }
        else if (kind == "summon" || eff == "summon")
        {
            bool ally = def.SummonKind == "ally";
            if (ally)
            {
                // valkyrie: winged helmet
                Fill(img, 9, 7, 14, 13, C("#d8c070"));
                Fill(img, 8, 8, 8, 12, C("#f0e090"));
                Fill(img, 15, 8, 15, 12, C("#b09040"));
                Line(img, 5, 7, 8, 10, C("#c8d0e0"), 2);
                Line(img, 18, 7, 15, 10, C("#c8d0e0"), 2);
                Fill(img, 10, 10, 13, 10, dark);
                Px(img, 11, 11, bright); Px(img, 13, 11, bright);
                Line(img, 11, 16, 12, 20, C("#c8a860"), 2);
            }
            else
            {
                // hydra: flame orb on a stand
                Fill(img, 8, 19, 15, 21, C("#6a4a3a"));
                Line(img, 12, 16, 12, 19, C("#8a6a4a"), 2);
                Disc(img, 12, 12, 4.6f, Fade(elem, 0.55f));
                Disc(img, 12, 12, 3.2f, elem);
                Disc(img, 11, 11, 1.4f, bright);
                Px(img, 12, 5, bright); Px(img, 9, 7, elem); Px(img, 15, 7, elem);
            }
        }
        else
        {
            switch (eff)
            {
                case "melee_strike":
                case "melee_arc":
                {
                    // blade with sweep arc
                    Line(img, 7, 18, 17, 6, C("#d0d8f0"), 2);
                    Line(img, 8, 17, 17, 6, C("#f4f8ff"), 1);
                    Line(img, 6, 12, 12, 16, treeCol, 2);
                    Px(img, 6, 19, C("#e0c060"));
                    if (def.Hits > 1)
                    {
                        Line(img, 4, 15, 13, 5, Fade(elem, 0.7f), 1);
                        Line(img, 18, 12, 11, 19, Fade(elem, 0.7f), 1);
                    }
                    if (def.Frenzy)
                    {
                        Line(img, 4, 6, 7, 9, bright, 1); Line(img, 4, 9, 7, 12, bright, 1); Line(img, 4, 12, 7, 15, bright, 1);
                    }
                    if (def.Stun > 0f || def.Knockback > 0f)
                    {
                        Px(img, 19, 5, bright); Px(img, 18, 6, bright); Px(img, 20, 6, bright); Px(img, 19, 7, bright);
                    }
                    if (def.DefenseZero)
                    {
                        Ring(img, 12, 12, 3.4f, 1.2f, Fade(elem, 0.6f));
                    }
                    // elemental accents for magic/lightning melee strikes
                    if (dtype == DamageType.Cold)
                    {
                        Px(img, 4, 5, C("#bfe8ff")); Px(img, 5, 4, C("#bfe8ff")); Px(img, 4, 6, C("#e8f8ff"));
                    }
                    else if (dtype == DamageType.Lightning)
                    {
                        Line(img, 16, 9, 13, 12, bright, 1); Line(img, 13, 12, 16, 14, bright, 1); Line(img, 13, 12, 11, 15, bright, 1);
                    }
                    else if (dtype == DamageType.Magic)
                    {
                        Ring(img, 12, 12, 6.6f, 1.0f, Fade(elem, 0.7f));
                    }
                    else if (dtype == DamageType.Fire)
                    {
                        Disc(img, 4, 8, 1.6f, elem); Px(img, 4, 5, bright); Px(img, 3, 6, Fade(elem, 0.8f));
                    }
                    break;
                }
                case "whirlwind":
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float a0 = i * 2.1f + hash * 0.01f;
                        for (float t = 0; t < 4.6f; t += 0.25f)
                        {
                            float r = 4.5f + t;
                            int x = (int)Mathf.Round(12 + Mathf.Cos(a0 + t * 0.9f) * r);
                            int y = (int)Mathf.Round(12 + Mathf.Sin(a0 + t * 0.9f) * r);
                            Px(img, x, y, i == 0 ? C("#e8eef8") : (i == 1 ? elem : treeCol));
                        }
                    }
                    Disc(img, 12, 12, 1.6f, bright);
                    break;
                }
                case "leap":
                {
                    for (float t = 0; t <= 1f; t += 0.08f)
                    {
                        float a = Mathf.Pi * t;
                        int x = (int)Mathf.Round(5 + 14 * t);
                        int y = (int)Mathf.Round(17 - Mathf.Sin(a) * 9f);
                        Px(img, x, y, Fade(elem, 0.7f));
                    }
                    Line(img, 17, 8, 19, 17, C("#e8eef8"), 2);
                    Line(img, 19, 17, 15, 14, C("#e8eef8"), 1);
                    Line(img, 19, 17, 22, 14, C("#e8eef8"), 1);
                    Fill(img, 4, 19, 10, 20, Fade(treeCol, 0.7f));
                    break;
                }
                case "projectile":
                {
                    bool weaponScale = def.Scale == "weapon";
                    if (def.Count > 1)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            Line(img, 5, 14 + i * 4, 16, 9 + i * 4, i == 0 ? C("#f0e4c8") : Fade(elem, 0.8f), i == 0 ? 2 : 1);
                            Px(img, 17, 8 + i * 4, bright);
                        }
                    }
                    else if (weaponScale)
                    {
                        Line(img, 5, 19, 17, 8, C("#b08a50"), 2);
                        Line(img, 17, 8, 20, 5, C("#e8eef8"), 2);
                        Line(img, 18, 5, 20, 5, treeCol, 1);
                        Px(img, 21, 5, bright);
                    }
                    else if (def.Pierce)
                    {
                        Disc(img, 11, 12, 4.6f, Fade(elem, 0.5f));
                        Disc(img, 11, 12, 3.2f, elem);
                        Disc(img, 10.2f, 11.2f, 1.3f, bright);
                        Line(img, 14, 12, 21, 12, bright, 1);
                        Px(img, 20, 9, elem); Px(img, 20, 15, elem);
                    }
                    else if (def.Homing)
                    {
                        for (float t = 0; t <= 1f; t += 0.06f)
                        {
                            int x = (int)Mathf.Round(4 + 12 * t);
                            int y = (int)Mathf.Round(16 - Mathf.Sin(t * Mathf.Pi) * 7f + t * 1.5f);
                            Px(img, x, y, Fade(treeCol, 0.8f));
                        }
                        Disc(img, 17, 11, 2.8f, elem);
                        Disc(img, 16.2f, 10.2f, 1.2f, bright);
                    }
                    else
                    {
                        // element-specific orb glyph
                        switch (dtype)
                        {
                            case DamageType.Cold:
                            {
                                // diamond ice shard
                                Line(img, 5, 12, 12, 7, bright, 2);
                                Line(img, 12, 7, 19, 12, bright, 2);
                                Line(img, 19, 12, 12, 17, Fade(elem, 0.9f), 2);
                                Line(img, 12, 17, 5, 12, Fade(elem, 0.9f), 2);
                                Fill(img, 11, 11, 13, 13, bright);
                                Px(img, 11, 11, Colors.White);
                                Px(img, 20, 8, bright); Px(img, 4, 16, elem);
                                break;
                            }
                            case DamageType.Lightning:
                            {
                                // zigzag bolt
                                Line(img, 13, 5, 9, 12, bright, 2);
                                Line(img, 9, 12, 14, 12, elem, 2);
                                Line(img, 14, 12, 10, 19, bright, 2);
                                Px(img, 16, 6, Colors.White); Px(img, 7, 17, elem); Px(img, 17, 16, bright);
                                break;
                            }
                            case DamageType.Poison:
                            {
                                // toxic droplet + bubbles
                                Disc(img, 12, 14, 4.2f, elem);
                                Line(img, 12, 5, 9, 11, elem, 2);
                                Line(img, 12, 5, 15, 11, elem, 2);
                                Disc(img, 11, 13, 1.8f, bright);
                                Px(img, 16, 8, bright); Px(img, 7, 7, Fade(elem, 0.8f)); Px(img, 18, 17, Fade(elem, 0.8f));
                                break;
                            }
                            case DamageType.Magic:
                            {
                                // 8-point arcane star
                                for (int k = -5; k <= 5; k++)
                                {
                                    Px(img, 12 + k, 12, Math.Abs(k) <= 1 ? Colors.White : bright);
                                    Px(img, 12, 12 + k, Math.Abs(k) <= 1 ? Colors.White : Fade(elem, 0.9f));
                                }
                                Disc(img, 12, 12, 2.2f, elem);
                                Px(img, 8, 8, bright); Px(img, 16, 8, bright); Px(img, 8, 16, bright); Px(img, 16, 16, bright);
                                break;
                            }
                            case DamageType.Fire:
                            {
                                // flame ball with trailing tongues
                                Disc(img, 12, 13, 4.6f, Fade(elem, 0.4f));
                                Disc(img, 12, 12, 3.4f, elem);
                                Disc(img, 11, 11, 1.7f, bright);
                                Line(img, 5, 14, 8, 11, Fade(elem, 0.7f), 1);
                                Line(img, 5, 17, 8, 14, Fade(elem, 0.5f), 1);
                                Px(img, 17, 6, bright); Px(img, 16, 5, elem);
                                break;
                            }
                            default:
                            {
                                Disc(img, 12, 12, 4.6f, Fade(elem, 0.35f));
                                Disc(img, 12, 12, 3.2f, elem);
                                Disc(img, 11, 11, 1.4f, bright);
                                Line(img, 5, 19, 8, 16, Fade(elem, 0.55f), 1);
                                Line(img, 8, 19, 11, 16, Fade(elem, 0.4f), 1);
                                break;
                            }
                        }
                    }
                    if (def.Slow > 0f || dtype == DamageType.Cold)
                    {
                        Px(img, 4, 5, C("#bfe8ff")); Px(img, 19, 18, C("#bfe8ff")); Px(img, 20, 4, C("#bfe8ff"));
                    }
                    break;
                }
                case "beam":
                {
                    int[] xs = { 3, 7, 5, 10, 8, 13, 11, 16, 14, 19, 17, 21 };
                    int[] ys = { 20, 17, 13, 12, 8, 7, 3, 4, 6, 5, 8, 2 };
                    for (int i = 0; i < xs.Length - 1; i++) Line(img, xs[i], ys[i], xs[i + 1], ys[i + 1], i % 2 == 0 ? bright : elem, 2);
                    Px(img, 2, 21, bright); Px(img, 22, 1, bright);
                    break;
                }
                case "nova":
                {
                    Ring(img, 12, 12, 7.5f, 1.6f, elem);
                    Disc(img, 12, 12, 2.6f, treeCol);
                    Disc(img, 11.2f, 11.2f, 1.2f, bright);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.Pi / 4f + (hash % 5) * 0.1f;
                        Line(img, (int)Mathf.Round(12 + Mathf.Cos(a) * 5f), (int)Mathf.Round(12 + Mathf.Sin(a) * 5f),
                            (int)Mathf.Round(12 + Mathf.Cos(a) * 10f), (int)Mathf.Round(12 + Mathf.Sin(a) * 10f), i % 2 == 0 ? bright : Fade(elem, 0.75f), 1);
                    }
                    break;
                }
                case "ground_aoe":
                {
                    bool burst = def.Burst || def.Delay > 0f;
                    // ground ellipse
                    for (int x = 4; x <= 19; x++)
                    {
                        float t = (x - 11.5f) / 7.5f;
                        float h = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)) * 3.2f;
                        int y = 18;
                        for (int k = 0; k < (int)Mathf.Max(1, h); k++) Px(img, x, y - k, Fade(elem, 0.55f));
                    }
                    if (burst)
                    {
                        // falling meteor + impact
                        Disc(img, 16, 5, 2.4f, bright);
                        Line(img, 15, 7, 11, 13, Fade(elem, 0.75f), 2);
                        Line(img, 10, 17, 6, 12, elem, 1); Line(img, 14, 17, 18, 13, elem, 1);
                    }
                    else
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            int x = 7 + (i * 3 + hash % 3) % 10;
                            Px(img, x, 14 - (i % 2) * 2, bright);
                            Px(img, x, 12 - (i % 2) * 2, Fade(elem, 0.75f));
                        }
                    }
                    break;
                }
                case "teleport":
                {
                    Ring(img, 8, 16, 4.6f, 1.4f, Fade(treeCol, 0.8f));
                    Ring(img, 16, 8, 4.6f, 1.4f, elem);
                    Disc(img, 16, 8, 1.8f, bright);
                    Px(img, 9, 15, bright);
                    Line(img, 11, 13, 13, 11, Fade(elem, 0.8f), 1);
                    Px(img, 21, 4, bright); Px(img, 3, 20, bright);
                    break;
                }
                case "debuff_aoe":
                {
                    // shout waves / fear / weaken
                    for (int r = 3; r <= 8; r += 2)
                    {
                        for (int a = -55; a <= 55; a += 8)
                        {
                            float rad = a * (Mathf.Pi / 180f);
                            Px(img, (int)Mathf.Round(6 + Mathf.Cos(rad) * r), (int)Mathf.Round(12 + Mathf.Sin(rad) * r), Fade(treeCol, 0.9f));
                        }
                    }
                    Disc(img, 5.5f, 12, 2.2f, bright);
                    if (def.Fear)
                    {
                        Fill(img, 16, 5, 18, 13, Fade(elem, 0.95f));
                        Fill(img, 16, 16, 18, 18, Fade(elem, 0.95f));
                    }
                    else if (def.WeakenPct > 0f || def.Slow > 0f)
                    {
                        Line(img, 16, 8, 16, 18, elem, 2);
                        Line(img, 16, 18, 13, 15, elem, 1);
                        Line(img, 16, 18, 19, 15, elem, 1);
                        if (def.Slow > 0f) { Line(img, 20, 8, 20, 16, Fade(elem, 0.7f), 1); Line(img, 20, 16, 18, 14, Fade(elem, 0.7f), 1); Line(img, 20, 16, 22, 14, Fade(elem, 0.7f), 1); }
                    }
                    break;
                }
                case "dash":
                default:
                {
                    // chevrons / generic slash
                    for (int i = 0; i < 3; i++)
                    {
                        Line(img, 6 + i * 4, 6, 10 + i * 4, 12, i == 0 ? bright : Fade(elem, 0.75f), 2);
                        Line(img, 10 + i * 4, 12, 6 + i * 4, 18, i == 0 ? bright : Fade(elem, 0.75f), 2);
                    }
                    break;
                }
            }
        }

        // per-skill deterministic variation: rune pips + a 7-bit skill-index rune bar (guarantees 90 distinct icons)
        int pips = 1 + hash % 3;
        for (int i = 0; i < pips; i++)
            Px(img, 4 + i * 2, 21, i == 0 ? bright : Fade(treeCol, 0.7f));
        if ((hash & 1) == 1) Px(img, 21, 2, Fade(elem, 0.85f));
        if ((hash & 2) == 2) Px(img, 3, 2, Fade(treeCol, 0.85f));
        int vidx = DataRegistry.SkillIndexMap.TryGetValue(def.Id, out int gi) ? gi : (hash & 127);
        for (int b = 0; b < 7; b++)
            Px(img, 5 + b, 2, ((vidx >> b) & 1) == 1 ? bright : Fade(treeCol, 0.55f));

        return ImageTexture.CreateFromImage(img);
    }
}
