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
            RegionRect = new Rect2(0, 0, 24, 32),
            Offset = new Vector2(0, -14),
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
            if (_sprite != null) _sprite.RegionRect = new Rect2(f * 24, 0, 24, 32);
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

/// <summary>Runtime pixel sprites for the 6 story NPCs (24x32, 2 idle frames side by side).</summary>
public static class NpcSprite
{
    private const int W = 24, H = 32;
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

    private static ImageTexture Build(NpcDef def)
    {
        var img = Image.CreateEmpty(W * 2, H, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        for (int f = 0; f < 2; f++) DrawNpc(img, def.Id, f * W, f);
        return ImageTexture.CreateFromImage(img);
    }

    private static void Px(Image img, int ox, int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        img.SetPixel(ox + x, y, c);
    }

    private static void Rect(Image img, int ox, int x0, int y0, int x1, int y1, Color c)
    {
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Px(img, ox, x, y, c);
    }

    private static void DrawNpc(Image img, string id, int ox, int frame)
    {
        // base palette per NPC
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

        // feet / robe base
        Rect(img, ox, 7, 27, 16, 30, cloakD);
        Rect(img, ox, 6, 28, 17, 30, cloakD);
        // body / cloak
        Rect(img, ox, 6, 15 + bob, 17, 28 + bob, cloak);
        Rect(img, ox, 6, 15 + bob, 7, 28 + bob, cloakL);
        Rect(img, ox, 16, 15 + bob, 17, 28 + bob, cloakD);
        // shoulders / trim
        Rect(img, ox, 5, 14 + bob, 18, 16 + bob, cloakL);
        Rect(img, ox, 11, 15 + bob, 12, 27 + bob, trim);
        // head
        Rect(img, ox, 8, 6 + bob, 15, 13 + bob, skin);
        Rect(img, ox, 8, 6 + bob, 9, 12 + bob, Light(skin, 1.12f));
        Rect(img, ox, 14, 7 + bob, 15, 13 + bob, skinD);
        // eyes
        Px(img, ox, 10, 10 + bob, outline);
        Px(img, ox, 13, 10 + bob, outline);
        if (id == "seraphina") { Px(img, ox, 10, 10 + bob, accent); Px(img, ox, 13, 10 + bob, accent); }

        switch (id)
        {
            case "moen":
                // hood + white beard + lantern
                Rect(img, ox, 7, 4 + bob, 16, 7 + bob, cloak);
                Rect(img, ox, 6, 6 + bob, 7, 13 + bob, cloakL);
                Rect(img, ox, 16, 6 + bob, 17, 13 + bob, cloakD);
                Rect(img, ox, 9, 13 + bob, 14, 15 + bob, C("#e8e4dc"));
                Rect(img, ox, 18, 18 + bob, 20, 21 + bob, C("#3a2a20"));
                Px(img, ox, 19, 19 + bob, accent); Px(img, ox, 19, 20 + bob, trim);
                break;
            case "pip":
                // big backpack + cap + grin
                Rect(img, ox, 3, 14 + bob, 5, 24 + bob, C("#7a5a30"));
                Rect(img, ox, 3, 14 + bob, 3, 24 + bob, C("#a07a40"));
                Rect(img, ox, 7, 4 + bob, 16, 5 + bob, trim);
                Rect(img, ox, 18, 20 + bob, 20, 24 + bob, C("#6a4a2a")); // sack
                Px(img, ox, 11, 12 + bob, C("#5a3020")); Px(img, ox, 12, 12 + bob, C("#5a3020"));
                break;
            case "greta":
                // apron + hammer + goggles
                Rect(img, ox, 8, 16 + bob, 15, 27 + bob, C("#c8b898"));
                Rect(img, ox, 9, 16 + bob, 9, 27 + bob, C("#e0d4b8"));
                Rect(img, ox, 8, 7 + bob, 15, 8 + bob, C("#2a2a34"));
                Px(img, ox, 10, 7 + bob, accent); Px(img, ox, 13, 7 + bob, accent);
                Rect(img, ox, 18, 14 + bob, 19, 22 + bob, C("#6a4a2a"));
                Rect(img, ox, 17, 12 + bob, 20, 14 + bob, C("#9a9aac"));
                break;
            case "ithelryn":
                // long star robe + star chart
                Rect(img, ox, 5, 22 + bob, 18, 30 + bob, cloak);
                Rect(img, ox, 5, 22 + bob, 6, 30 + bob, cloakL);
                Rect(img, ox, 7, 4 + bob, 16, 6 + bob, cloakD);
                Px(img, ox, 9, 18 + bob, accent); Px(img, ox, 14, 20 + bob, accent); Px(img, ox, 11, 24 + bob, accent);
                Rect(img, ox, 18, 18 + bob, 21, 21 + bob, C("#b08040"));
                Px(img, ox, 19, 19 + bob, accent);
                break;
            case "cass":
                // hood + quiver + bow
                Rect(img, ox, 7, 4 + bob, 16, 6 + bob, cloak);
                Rect(img, ox, 6, 6 + bob, 7, 13 + bob, cloakL);
                Rect(img, ox, 16, 6 + bob, 17, 13 + bob, cloakD);
                Rect(img, ox, 18, 10 + bob, 19, 22 + bob, C("#5a4030"));
                Px(img, ox, 18, 10 + bob, accent); Px(img, ox, 19, 11 + bob, C("#d8c070"));
                Rect(img, ox, 2, 14 + bob, 2, 24 + bob, C("#8a6a40"));
                Rect(img, ox, 3, 14 + bob, 3, 24 + bob, C("#c8b090"));
                break;
            case "seraphina":
                // broken armor + spirit flame + sword
                Rect(img, ox, 5, 14 + bob, 18, 15 + bob, cloakL);
                Rect(img, ox, 11, 15 + bob, 12, 27 + bob, trim);
                Rect(img, ox, 18, 8 + bob, 19, 26 + bob, C("#c8d0e8"));
                Rect(img, ox, 17, 26 + bob, 20, 27 + bob, C("#8a92ac"));
                // spirit flame above head
                int fy = frame == 0 ? 2 : 1;
                Px(img, ox, 11, fy + bob, accent); Px(img, ox, 12, fy + bob, accent);
                Px(img, ox, 11, fy + 1 + bob, Light(accent, 1.2f)); Px(img, ox, 12, fy + 1 + bob, accent);
                break;
        }

        // outline pass
        var copy = new Color[W, H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                copy[x, y] = img.GetPixel(ox + x, y);
        bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && copy[x, y].A > 0.5f;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (Opaque(x, y)) continue;
                if (Opaque(x - 1, y) || Opaque(x + 1, y) || Opaque(x, y - 1) || Opaque(x, y + 1))
                    Px(img, ox, x, y, outline);
            }
    }
}
