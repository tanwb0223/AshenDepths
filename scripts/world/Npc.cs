using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Story NPC standing in the start-room safe hub. Draws a runtime-generated 2-frame
/// idle sprite (24x32), always shows its name label, and a gold `!` (has offer) or
/// `?` (has turn-in) above the name. Labels hide while a dialogue is open.
/// </summary>
public partial class Npc : Node2D
{
    public Level Level;
    public NpcDef Def;
    public string Id => Def?.Id ?? "";

    private Sprite2D _sprite;
    private Sprite2D _shadow;
    private DrawNode _label;
    private float _t;
    private int _frame = -1;
    private Texture2D _tex;

    public override void _Ready()
    {
        _t = GD.Randf() * 4f;
        _tex = NpcSprite.Get(Def);
        _shadow = new Sprite2D { Texture = UiKit.Tex("fx/shadow.png"), Scale = new Vector2(0.8f, 0.8f) };
        AddChild(_shadow);
        _sprite = new Sprite2D
        {
            Texture = _tex,
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 48, 64),
            Offset = new Vector2(0, -28),
            Scale = Vector2.One * 0.5f,
        };
        AddChild(_sprite);
        _label = new DrawNode { ZIndex = 4, OnDraw = DrawLabel };
        AddChild(_label);
    }

    private bool HiddenForDialogue()
    {
        var dlg = Game.I?.Ui?.Dialogue;
        return dlg != null && dlg.Visible && dlg.CurrentNpcId == Id;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        int f = ((int)(_t * 2.2f)) % 2;
        if (f != _frame)
        {
            _frame = f;
            if (_sprite != null) _sprite.RegionRect = new Rect2(f * 48, 0, 48, 64);
        }
        _label?.QueueRedraw();
    }

    private void DrawLabel(DrawNode d)
    {
        if (Def == null || HiddenForDialogue()) return;
        Color nameCol = Def.Slot == 0 ? UiKit.Gold : new Color("#e8e4d8");
        UiKit.DrawText(d, Def.Name, 0, -34, nameCol, 12, outline: true, align: 1);
        bool turnin = Story.HasTurnin(this);
        bool offer = !turnin && Story.HasOffer(this);
        if (turnin)
            UiKit.DrawText(d, "?", 0, -50, UiKit.Gold, 16, outline: true, align: 1);
        else if (offer)
            UiKit.DrawText(d, "!", 0, -50, UiKit.Gold, 16, outline: true, align: 1);
    }

    /// <summary>Interaction radius for click hit-testing (22px, same as altar).</summary>
    public bool Hit(Vector2 worldPos) => (Position + new Vector2(0, -8)).DistanceTo(worldPos) < 22f;
}

/// <summary>
/// Runtime pixel sprites for the 6 story NPCs. Native 2x art: 48x64 frames, 2 idle frames
/// side by side (96x64 texture), drawn at 0.5 logical scale so texels map 1:1 at 720p.
/// Logical layout stays on a 24x32 grid with fine 1px highlights, folds and hairline outlines.
/// </summary>
public static class NpcSprite
{
    private const int W = 24, H = 32;
    private const int K = 2, TW = W * K, TH = H * K;
    private static readonly Dictionary<string, ImageTexture> Cache = new();

    public static void ClearCache() => Cache.Clear();

    public static Texture2D Get(NpcDef def)
    {
        if (def == null) return UiKit.Tex("actors/hero.png");
        if (Cache.TryGetValue(def.Id, out var t)) return t;
        t = Build(def);
        Cache[def.Id] = t;
        return t;
    }

    private static Color C(string hex) => Color.FromHtml(hex);
    private static Color Dark(Color c, float f) => new(Mathf.Clamp(c.R * f, 0, 1), Mathf.Clamp(c.G * f, 0, 1), Mathf.Clamp(c.B * f, 0, 1), 1f);
    private static Color Light(Color c, float f) => new(Mathf.Clamp(c.R * f, 0, 1), Mathf.Clamp(c.G * f, 0, 1), Mathf.Clamp(c.B * f, 0, 1), 1f);
    private static Color Mix(Color a, Color b, float t) => new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, 1f);

    private static ImageTexture Build(NpcDef def)
    {
        var img = Image.CreateEmpty(TW * 2, TH, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        for (int f = 0; f < 2; f++) DrawNpc(img, def.Id, f * TW, f);
        return ImageTexture.CreateFromImage(img);
    }

    // ------------------------------------------------------------ hi-res helpers

    /// <summary>Single texture pixel (1px = 0.5 logical px; used for fine highlights).</summary>
    private static void Hp(Image img, int ox, float hx, float hy, Color c)
    {
        int x = Mathf.RoundToInt(hx), y = Mathf.RoundToInt(hy);
        if (x < 0 || y < 0 || x >= TW || y >= TH) return;
        img.SetPixel(ox + x, y, new Color(c.R, c.G, c.B, 1f));
    }

    /// <summary>Logical pixel -> 2x2 block.</summary>
    private static void Px(Image img, int ox, int x, int y, Color c)
    {
        int hx = x * K, hy = y * K;
        for (int dy = 0; dy < K; dy++)
            for (int dx = 0; dx < K; dx++)
                Hp(img, ox, hx + dx, hy + dy, c);
    }

    private static void Rect(Image img, int ox, int x0, int y0, int x1, int y1, Color c)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                Px(img, ox, x, y, c);
    }

    /// <summary>1px-thick horizontal line in logical coordinates (fine seam / trim).</summary>
    private static void HLine(Image img, int ox, float x0, float x1, float y, Color c)
    {
        int hy = Mathf.RoundToInt(y * K);
        int a = Mathf.RoundToInt(Mathf.Min(x0, x1) * K), b = Mathf.RoundToInt(Mathf.Max(x0, x1) * K);
        for (int x = a; x <= b; x++) Hp(img, ox, x, hy, c);
    }

    private static void VLine(Image img, int ox, float x, float y0, float y1, Color c)
    {
        int hx = Mathf.RoundToInt(x * K);
        int a = Mathf.RoundToInt(Mathf.Min(y0, y1) * K), b = Mathf.RoundToInt(Mathf.Max(y0, y1) * K);
        for (int y = a; y <= b; y++) Hp(img, ox, hx, y, c);
    }

    private static void Circle(Image img, int ox, float cx, float cy, float r, Color c)
    {
        float hcx = cx * K, hcy = cy * K, hr = r * K;
        for (int y = (int)Mathf.Floor(hcy - hr); y <= (int)Mathf.Ceil(hcy + hr); y++)
            for (int x = (int)Mathf.Floor(hcx - hr); x <= (int)Mathf.Ceil(hcx + hr); x++)
            {
                float dx = x - hcx, dy = y - hcy;
                if (dx * dx + dy * dy <= hr * hr) Hp(img, ox, x, y, c);
            }
    }

    /// <summary>1px-resolution 4-point sparkle centred on a logical point.</summary>
    private static void Star(Image img, int ox, float cx, float cy, Color c)
    {
        int hx = Mathf.RoundToInt(cx * K), hy = Mathf.RoundToInt(cy * K);
        for (int d = -2; d <= 2; d++) { Hp(img, ox, hx + d, hy, c); Hp(img, ox, hx, hy + d, c); }
        Hp(img, ox, hx - 1, hy - 1, c); Hp(img, ox, hx + 1, hy - 1, c);
        Hp(img, ox, hx - 1, hy + 1, c); Hp(img, ox, hx + 1, hy + 1, c);
    }

    /// <summary>1px rim shading (top/left light, bottom/right shadow) + 1px hairline outline for one frame.</summary>
    private static void FinishFrame(Image img, int ox, Color outline)
    {
        var solid = new bool[TW, TH];
        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
                solid[x, y] = img.GetPixel(ox + x, y).A > 0.5f;
        bool S(int x, int y) => x >= 0 && y >= 0 && x < TW && y < TH && solid[x, y];
        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                if (!solid[x, y]) continue;
                float m = 1f;
                if (!S(x, y - 1)) m += 0.14f;
                if (!S(x - 1, y)) m += 0.06f;
                if (!S(x, y + 1)) m -= 0.18f;
                if (!S(x + 1, y)) m -= 0.09f;
                if (m == 1f) continue;
                var col = img.GetPixel(ox + x, y);
                img.SetPixel(ox + x, y, new Color(Mathf.Clamp(col.R * m, 0, 1), Mathf.Clamp(col.G * m, 0, 1), Mathf.Clamp(col.B * m, 0, 1), col.A));
            }
        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                if (solid[x, y]) continue;
                if (S(x - 1, y) || S(x + 1, y) || S(x, y - 1) || S(x, y + 1))
                    img.SetPixel(ox + x, y, outline);
            }
    }

    // ------------------------------------------------------------ drawing

    private static void DrawNpc(Image img, string id, int ox, int frame)
    {
        Color cloak, cloakL, cloakD, skin, skinD, trim, accent;
        switch (id)
        {
            case "pip":
                cloak = C("#6a5a32"); cloakL = C("#8a7644"); cloakD = C("#3c321c");
                skin = C("#d8a078"); skinD = C("#9a6a50"); trim = C("#5a7a3a"); accent = C("#d8c070"); break;
            case "greta":
                cloak = C("#7a4a2a"); cloakL = C("#a06a3c"); cloakD = C("#46281a");
                skin = C("#d8a078"); skinD = C("#9a6a50"); trim = C("#8a8a9c"); accent = C("#ffb040"); break;
            case "ithelryn":
                cloak = C("#2a3a7a"); cloakL = C("#4a62b8"); cloakD = C("#18224a");
                skin = C("#e0c0a8"); skinD = C("#a08068"); trim = C("#e8d070"); accent = C("#c58cff"); break;
            case "cass":
                cloak = C("#2f4a3a"); cloakL = C("#4e7358"); cloakD = C("#1c2e24");
                skin = C("#d8b090"); skinD = C("#9a7458"); trim = C("#7a5a3a"); accent = C("#c8e070"); break;
            case "seraphina":
                cloak = C("#8a92ac"); cloakL = C("#c8d0e8"); cloakD = C("#4c5468");
                skin = C("#9ae0ff"); skinD = C("#5a90b0"); trim = C("#3a8ad0"); accent = C("#8ae0ff"); break;
            default: // moen
                cloak = C("#4a4658"); cloakL = C("#6a6680"); cloakD = C("#2a2838");
                skin = C("#d8a078"); skinD = C("#9a6a50"); trim = C("#ffb040"); accent = C("#ffd45a"); break;
        }
        int bob = frame == 1 ? 1 : 0;
        Color outline = new Color(0.055f, 0.04f, 0.086f, 1f);
        Color cloakHH = Light(cloak, 1.34f), cloakDD = Dark(cloak, 0.62f);
        Color trimL = Light(trim, 1.35f), trimD = Dark(trim, 0.62f);

        // ---- feet / robe base ----
        Rect(img, ox, 7, 27, 16, 30, cloakD);
        Rect(img, ox, 6, 28, 17, 30, cloakD);
        HLine(img, ox, 6.5f, 16.5f, 30.4f, cloakDD);
        VLine(img, ox, 8.4f, 28 + bob * 0.5f, 30, Dark(cloakD, 0.7f));
        VLine(img, ox, 16, 28 + bob * 0.5f, 30, Dark(cloakD, 0.7f));

        // ---- body / cloak ----
        Rect(img, ox, 6, 15 + bob, 17, 28 + bob, cloak);
        Rect(img, ox, 6, 15 + bob, 7, 28 + bob, cloakL);
        Rect(img, ox, 16, 15 + bob, 17, 28 + bob, cloakD);
        HLine(img, ox, 6.2f, 8.4f, 15.2f + bob, cloakHH);
        VLine(img, ox, 6.2f, 16 + bob, 27 + bob, cloakHH);
        // 1px fold shadows
        VLine(img, ox, 9.6f, 17 + bob, 25 + bob, Dark(cloak, 0.78f));
        VLine(img, ox, 14.4f, 18 + bob, 26 + bob, Dark(cloak, 0.72f));
        VLine(img, ox, 17, 17 + bob, 27 + bob, Dark(cloakD, 0.8f));
        // belt
        HLine(img, ox, 6, 17, 21 + bob, trimD);
        HLine(img, ox, 6, 17, 21.6f + bob, trim);
        Px(img, ox, 11, 21 + bob, accent); Px(img, ox, 12, 21 + bob, accent);
        Hp(img, ox, 11 * 2, (21 + bob) * 2, Light(accent, 1.45f));
        Hp(img, ox, 12 * 2 + 1, (21 + bob) * 2 + 1, Dark(accent, 0.72f));

        // ---- shoulders / trim ----
        Rect(img, ox, 5, 14 + bob, 18, 16 + bob, cloakL);
        HLine(img, ox, 5, 18, 14 + bob, cloakHH);
        VLine(img, ox, 5, 14.3f + bob, 16.6f + bob, cloakL);
        Rect(img, ox, 11, 15 + bob, 12, 27 + bob, trim);
        VLine(img, ox, 11, 15 + bob, 27 + bob, trimL);
        VLine(img, ox, 13, 15.5f + bob, 27 + bob, trimD);

        // ---- head ----
        Rect(img, ox, 8, 6 + bob, 15, 13 + bob, skin);
        Rect(img, ox, 8, 6 + bob, 9, 12 + bob, Light(skin, 1.12f));
        Rect(img, ox, 14, 7 + bob, 15, 13 + bob, skinD);
        HLine(img, ox, 8, 9.6f, 6.2f + bob, Light(skin, 1.3f));
        VLine(img, ox, 15.4f, 7.5f + bob, 13 + bob, Dark(skinD, 0.82f));
        // eyes with 1px glints + mouth + chin shade
        Color eyeCol = id == "seraphina" ? Dark(accent, 0.75f) : outline;
        Color eyeGlint = id == "seraphina" ? Light(accent, 1.55f) : Light(skin, 1.55f);
        Px(img, ox, 10, 10 + bob, eyeCol); Px(img, ox, 13, 10 + bob, eyeCol);
        Hp(img, ox, 10 * K, (10 + bob) * K, eyeGlint);
        Hp(img, ox, 13 * K, (10 + bob) * K, eyeGlint);
        HLine(img, ox, 11, 12.5f, 12.2f + bob, Dark(skinD, 0.72f));
        HLine(img, ox, 10, 13, 13.3f + bob, Dark(skinD, 0.88f));

        // ---- per-NPC outfit & props ----
        switch (id)
        {
            case "moen":
                // deep hood + white beard + warm lantern
                Rect(img, ox, 7, 4 + bob, 16, 7 + bob, cloak);
                Rect(img, ox, 6, 6 + bob, 7, 13 + bob, cloakL);
                Rect(img, ox, 16, 6 + bob, 17, 13 + bob, cloakD);
                HLine(img, ox, 7, 16, 4 + bob, cloakHH);
                VLine(img, ox, 6.2f, 6 + bob, 13 + bob, cloakHH);
                VLine(img, ox, 10.2f, 5 + bob, 8 + bob, Dark(cloak, 0.75f));
                VLine(img, ox, 13.8f, 5 + bob, 8 + bob, Dark(cloak, 0.75f));
                Rect(img, ox, 9, 13 + bob, 14, 15 + bob, C("#e8e4dc"));
                HLine(img, ox, 9.2f, 13.8f, 13.2f + bob, C("#faf8f2"));
                VLine(img, ox, 10.2f, 14.4f + bob, 15.9f + bob, C("#b8b4ac"));
                VLine(img, ox, 12.2f, 14.6f + bob, 16f + bob, C("#b8b4ac"));
                Hp(img, ox, 11 * K, 15 * K + 1, C("#d0ccc4"));
                // lantern
                HLine(img, ox, 18, 20, 18 + bob, C("#7a6a50"));
                Rect(img, ox, 18, 18 + bob, 20, 21 + bob, C("#3a2a20"));
                Rect(img, ox, 19, 19 + bob, 19, 20 + bob, accent);
                Px(img, ox, 19, 20 + bob, trim);
                Hp(img, ox, 19 * K, (19 + bob) * K, C("#fff8d8"));
                HLine(img, ox, 18, 20, 21.5f + bob, C("#231810"));
                Star(img, ox, 19, 19.6f + bob, C("#fff0a8"));
                break;

            case "pip":
                // big backpack + cap + satchel + grin
                Rect(img, ox, 3, 14 + bob, 5, 24 + bob, C("#7a5a30"));
                Rect(img, ox, 3, 14 + bob, 3, 24 + bob, C("#a07a40"));
                HLine(img, ox, 3, 5, 14 + bob, C("#c49e60"));
                VLine(img, ox, 5.4f, 15 + bob, 24 + bob, C("#4e3820"));
                HLine(img, ox, 3, 5, 19 + bob, C("#5c4226"));
                HLine(img, ox, 3, 5, 24.4f + bob, C("#3a2a18"));
                Px(img, ox, 4, 16 + bob, accent);
                Hp(img, ox, 8 * K, (16 + bob) * K, Light(accent, 1.4f));
                Rect(img, ox, 7, 4 + bob, 16, 5 + bob, trim);
                HLine(img, ox, 7, 16, 4 + bob, trimL);
                VLine(img, ox, 8.4f, 6 + bob, 8 + bob, Dark(trim, 0.75f));
                // satchel
                Rect(img, ox, 18, 20 + bob, 20, 24 + bob, C("#6a4a2a"));
                HLine(img, ox, 18, 20, 20 + bob, C("#8a6a40"));
                HLine(img, ox, 18, 20, 23.6f + bob, C("#4a301c"));
                Px(img, ox, 19, 21 + bob, accent);
                // wide grin
                Px(img, ox, 11, 12 + bob, C("#5a3020")); Px(img, ox, 12, 12 + bob, C("#5a3020"));
                Hp(img, ox, 11 * K, (12.8f + bob) * K, C("#f0e6d4"));
                Hp(img, ox, 12 * K + 1, (12.8f + bob) * K, C("#f0e6d4"));
                break;

            case "greta":
                // apron + pocket + goggles + forge hammer
                Rect(img, ox, 8, 16 + bob, 15, 27 + bob, C("#c8b898"));
                Rect(img, ox, 9, 16 + bob, 9, 27 + bob, C("#e0d4b8"));
                VLine(img, ox, 14.8f, 16.5f + bob, 27 + bob, C("#9a8c70"));
                HLine(img, ox, 8, 15, 16 + bob, C("#eee4cc"));
                HLine(img, ox, 10, 13, 21 + bob, C("#9a8c70"));
                Px(img, ox, 11, 21 + bob, C("#8a7a5e")); Px(img, ox, 12, 21 + bob, C("#8a7a5e"));
                HLine(img, ox, 10, 13, 22 + bob, C("#7a6c54"));
                // goggles
                Rect(img, ox, 8, 7 + bob, 15, 8 + bob, C("#2a2a34"));
                HLine(img, ox, 8, 15, 7 + bob, C("#4a4a58"));
                Circle(img, ox, 10.4f, 7.5f + bob, 1.4f, C("#3a3a46"));
                Circle(img, ox, 13.6f, 7.5f + bob, 1.4f, C("#3a3a46"));
                Hp(img, ox, 10.4f * K - 1, (7.5f + bob) * K - 1, accent);
                Hp(img, ox, 13.6f * K - 1, (7.5f + bob) * K - 1, accent);
                // hammer
                Rect(img, ox, 18, 14 + bob, 19, 22 + bob, C("#6a4a2a"));
                VLine(img, ox, 18.2f, 15 + bob, 22 + bob, C("#8a6438"));
                VLine(img, ox, 20, 14 + bob, 22 + bob, C("#3f2a18"));
                Rect(img, ox, 17, 12 + bob, 20, 14 + bob, C("#9a9aac"));
                HLine(img, ox, 17, 20, 12 + bob, C("#c8c8dc"));
                HLine(img, ox, 17, 20, 14.4f + bob, C("#6a6a7c"));
                Hp(img, ox, 17 * K, (12 + bob) * K, C("#e0e0f0"));
                break;

            case "ithelryn":
                // long star robe + hood + constellation + parchment
                Rect(img, ox, 5, 22 + bob, 18, 30 + bob, cloak);
                Rect(img, ox, 5, 22 + bob, 6, 30 + bob, cloakL);
                VLine(img, ox, 5.2f, 22 + bob, 30 + bob, Light(cloakL, 1.25f));
                HLine(img, ox, 5, 18, 30 + bob, trimD);
                HLine(img, ox, 5.4f, 17.6f, 22 + bob, trim);
                Rect(img, ox, 7, 4 + bob, 16, 6 + bob, cloakD);
                HLine(img, ox, 7, 16, 4 + bob, Dark(cloakL, 0.9f));
                VLine(img, ox, 8.4f, 5 + bob, 6 + bob, cloak);
                // constellation chart (faint 1px lines + stars)
                VLine(img, ox, 9.6f, 17 + bob, 23 + bob, Dark(cloakD, 0.88f));
                HLine(img, ox, 9.6f, 14.4f, 19.4f + bob, Dark(cloakD, 0.88f));
                Star(img, ox, 9.5f, 17.2f + bob, accent);
                Star(img, ox, 14.4f, 19.4f + bob, accent);
                Star(img, ox, 11.4f, 24.4f + bob, Light(accent, 1.3f));
                Px(img, ox, 13, 26 + bob, accent);
                Hp(img, ox, 13 * K + 1, (26 + bob) * K + 1, Light(accent, 1.4f));
                // parchment scroll
                Rect(img, ox, 18, 18 + bob, 21, 21 + bob, C("#b08040"));
                HLine(img, ox, 18, 21, 18 + bob, C("#dcb476"));
                HLine(img, ox, 18, 21, 21.6f + bob, C("#7a5428"));
                VLine(img, ox, 21.5f, 18.4f + bob, 21.4f + bob, C("#8a6234"));
                Px(img, ox, 19, 19 + bob, accent);
                Hp(img, ox, 19 * K, (20 + bob) * K, C("#7a5428"));
                Hp(img, ox, 20 * K, (19 + bob) * K + 1, C("#e8d090"));
                break;

            case "cass":
                // hood + quiver with arrows + curved bow
                Rect(img, ox, 7, 4 + bob, 16, 6 + bob, cloak);
                HLine(img, ox, 7, 16, 4 + bob, cloakHH);
                VLine(img, ox, 10.2f, 5 + bob, 8 + bob, Dark(cloak, 0.74f));
                VLine(img, ox, 13.8f, 5 + bob, 8 + bob, Dark(cloak, 0.74f));
                Rect(img, ox, 6, 6 + bob, 7, 13 + bob, cloakL);
                Rect(img, ox, 16, 6 + bob, 17, 13 + bob, cloakD);
                VLine(img, ox, 6.2f, 6 + bob, 13 + bob, cloakHH);
                // quiver + fletchings
                Rect(img, ox, 18, 10 + bob, 19, 22 + bob, C("#5a4030"));
                VLine(img, ox, 18, 10 + bob, 22 + bob, C("#7c5a42"));
                VLine(img, ox, 19.6f, 10 + bob, 22 + bob, C("#38261a"));
                Px(img, ox, 18, 10 + bob, accent);
                Hp(img, ox, 18 * K, (9 + bob) * K, C("#e0c878"));
                Hp(img, ox, 19 * K + 1, (9 + bob) * K, C("#b8a050"));
                Hp(img, ox, 18 * K + 1, (8 + bob) * K + 1, C("#d8c070"));
                // curved bow (1px) + string
                for (int i = 0; i <= 20; i++)
                {
                    float t = i / 20f, yy = 13.5f + t * 11f;
                    float xx = 3.4f - Mathf.Sin(t * Mathf.Pi) * 2.2f;
                    Hp(img, ox, xx * K, (yy + bob * 0.5f) * K, C("#8a6a40"));
                    Hp(img, ox, xx * K + 1, (yy + bob * 0.5f) * K, C("#c8b090"));
                }
                VLine(img, ox, 3.6f, 13.6f + bob * 0.5f, 24.4f + bob * 0.5f, C("#d8d0c0"));
                // cloak clasp
                Px(img, ox, 11, 15 + bob, accent);
                Hp(img, ox, 11 * K, (15 + bob) * K, Light(accent, 1.4f));
                break;

            case "seraphina":
                // broken spirit armor, sword, spirit flame
                Rect(img, ox, 5, 14 + bob, 18, 15 + bob, cloakL);
                HLine(img, ox, 5, 18, 14 + bob, Light(cloakL, 1.22f));
                VLine(img, ox, 5, 14.3f + bob, 15.6f + bob, cloakL);
                Rect(img, ox, 11, 15 + bob, 12, 27 + bob, trim);
                VLine(img, ox, 11, 15 + bob, 27 + bob, trimL);
                VLine(img, ox, 13, 15.4f + bob, 27 + bob, trimD);
                // broken plate cracks (1px)
                VLine(img, ox, 8.4f, 16 + bob, 19 + bob, Dark(cloakD, 0.68f));
                HLine(img, ox, 8.4f, 10.4f, 19.4f + bob, Dark(cloakD, 0.68f));
                HLine(img, ox, 14, 16.6f, 17.4f + bob, Dark(cloakD, 0.68f));
                // sword
                Rect(img, ox, 18, 8 + bob, 19, 26 + bob, C("#c8d0e8"));
                VLine(img, ox, 18, 8 + bob, 26 + bob, C("#f4f7ff"));
                VLine(img, ox, 19.6f, 8 + bob, 26 + bob, C("#8a92ac"));
                Rect(img, ox, 17, 26 + bob, 20, 27 + bob, C("#8a92ac"));
                HLine(img, ox, 17, 20, 26 + bob, C("#d0d8f0"));
                Px(img, ox, 18, 6 + bob, C("#eef2ff"));
                Px(img, ox, 19, 6 + bob, C("#c8d0e8"));
                Hp(img, ox, 18 * K, (7 + bob) * K, C("#ffffff"));
                // spirit flame above head (layered, opaque, animated)
                int fy = frame == 0 ? 2 : 1;
                Color glowDim = Mix(accent, cloakD, 0.62f);
                Circle(img, ox, 11.8f, fy + 0.4f + bob, 1.9f, glowDim);
                Px(img, ox, 11, fy + bob, accent); Px(img, ox, 12, fy + bob, accent);
                Px(img, ox, 11, fy + 1 + bob, Light(accent, 1.25f)); Px(img, ox, 12, fy + 1 + bob, accent);
                Hp(img, ox, 11 * K, (fy + bob) * K, Colors.White);
                Hp(img, ox, 12 * K + 1, (fy + 1 + bob) * K, Light(accent, 1.5f));
                Star(img, ox, 10.0f, fy - 0.4f + bob, Light(accent, 1.15f));
                Px(img, ox, 13, fy + 2 + bob, Mix(accent, cloak, 0.35f));
                break;
        }

        FinishFrame(img, ox, outline);
    }
}
