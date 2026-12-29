using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>HUD root: bottom bar (orbs / skill slots / xp) + overlay (minimap / messages / boss bar).</summary>
public partial class Hud : Control
{
    public Level Level;
    public readonly List<Msg> Messages = new();

    public class Msg
    {
        public string Text;
        public Color Color;
        public float Age;
    }

    private HudBar _bar;
    private HudOverlay _overlay;
    public float QuestFlash;

    // achievement toast (top-right)
    private string _toastTitle;
    private string _toastDesc;
    private float _toastTime;
    public bool ToastVisible => _toastTime > 0f;
    public string ToastTitle => _toastTitle;
    public string ToastDesc => _toastDesc;

    public void ShowAchievementToast(AchievementDef def)
    {
        if (def == null) return;
        _toastTitle = def.Name;
        _toastDesc = def.Desc;
        _toastTime = 4.5f;
    }

    /// <summary>Truncates text with an ellipsis so it never overflows a pixel width.</summary>
    public static string FitText(string s, int size, float maxWidth)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (UiKit.TextSize(s, size).X <= maxWidth) return s;
        while (s.Length > 1 && UiKit.TextSize(s + "…", size).X > maxWidth)
            s = s.Substring(0, s.Length - 1);
        return s + "…";
    }

    public void DrawToast(CanvasItem ci)
    {
        if (_toastTime <= 0f || string.IsNullOrEmpty(_toastTitle)) return;
        float a = Mathf.Clamp(_toastTime > 4f ? (4.5f - _toastTime) / 0.5f : Mathf.Min(1f, _toastTime / 0.6f), 0f, 1f);
        var r = new Rect2(442, 96, 190, 36);
        ci.DrawRect(r, new Color(0.06f, 0.05f, 0.1f, 0.92f * a));
        ci.DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), new Color(0.85f, 0.7f, 0.3f, 0.9f * a));
        ci.DrawRect(new Rect2(r.Position.X, r.End.Y - 1, r.Size.X, 1), new Color(0.3f, 0.26f, 0.4f, 0.9f * a));
        float maxW = r.Size.X - 12f;
        UiKit.DrawText(ci, "成就解锁", r.Position.X + 6, r.Position.Y + 4, new Color(0.95f, 0.8f, 0.4f, a), 10, false);
        UiKit.DrawText(ci, FitText(_toastTitle, 12, maxW), r.Position.X + 6, r.Position.Y + 15, new Color(1f, 1f, 1f, a), 12, false);
        UiKit.DrawText(ci, FitText(_toastDesc ?? "", 10, maxW), r.Position.X + 6, r.Position.Y + 28, new Color(0.7f, 0.68f, 0.78f, a), 10, false);
    }

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;

        _overlay = new HudOverlay { Hud = this, MouseFilter = MouseFilterEnum.Ignore, Position = Vector2.Zero, Size = new Vector2(640, 360) };
        AddChild(_overlay);
        _bar = new HudBar { Hud = this, Position = new Vector2(0, 300), Size = new Vector2(640, 60), MouseFilter = MouseFilterEnum.Stop };
        AddChild(_bar);
        _bar.Build();
    }

    public void Bind(Level level)
    {
        Level = level;
        if (_bar != null) _bar.Level = level;
        if (_overlay != null) _overlay.Level = level;
    }

    public void AddMessage(string text, Color color)
    {
        Messages.Add(new Msg { Text = text, Color = color, Age = 0f });
        while (Messages.Count > 7) Messages.RemoveAt(0);
    }

    public void FlashQuest()
    {
        QuestFlash = 0.6f;
        AudioManager.I?.PlaySfx("ui_click", -14f, 0.03f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (QuestFlash > 0f) QuestFlash = Mathf.Max(0f, QuestFlash - dt);
        if (_toastTime > 0f) _toastTime = Mathf.Max(0f, _toastTime - dt);
        for (int i = Messages.Count - 1; i >= 0; i--)
        {
            Messages[i].Age += dt;
            if (Messages[i].Age > 7f) Messages.RemoveAt(i);
        }
        _bar?.QueueRedraw();
        _overlay?.QueueRedraw();
    }
}

public partial class HudBar : Control
{
    public Hud Hud;
    public Level Level;

    private Rect2[] _skillRects = System.Array.Empty<Rect2>();
    private int[] _activeIndices = System.Array.Empty<int>();
    private float[] _prevCd = System.Array.Empty<float>();
    private float[] _readyFlash = System.Array.Empty<float>();
    private string _layoutClass = "";
    private int _layoutActiveCount = -1;
    private Rect2 _potionRect;
    private Rect2 _xpRect;
    private const int MaxHotkeySlots = 10;
    private const int StartX = 200, Pitch = 29, SlotY = 17;

    public void Build()
    {
        ProcessMode = ProcessModeEnum.Always;
        MouseDefaultCursorShape = CursorShape.Arrow;
        RefreshLayout();
    }

    /// <summary>Layout is derived from the current class's active skills in data/skills.json.</summary>
    private void RefreshLayout()
    {
        string classId = Game.I?.Data?.ClassId ?? "warrior";
        var actives = DataRegistry.ActiveSkills(classId);
        int n = Mathf.Clamp(actives.Count, 1, MaxHotkeySlots);
        _skillRects = new Rect2[n];
        _activeIndices = new int[n];
        _prevCd = new float[n];
        _readyFlash = new float[n];
        for (int i = 0; i < n; i++)
        {
            _skillRects[i] = new Rect2(StartX + i * Pitch, SlotY, 26, 26);
            _activeIndices[i] = DataRegistry.Skills.IndexOf(actives[i]);
        }
        _potionRect = new Rect2(StartX + n * Pitch + 4, SlotY, 26, 26);
        _xpRect = new Rect2(StartX, 8, n * Pitch + 20, 4);
        _layoutClass = classId;
        _layoutActiveCount = actives.Count;
    }

    public override void _Process(double delta)
    {
        if (_readyFlash.Length == 0) return;
        bool any = false;
        float dt = (float)delta;
        for (int i = 0; i < _readyFlash.Length; i++)
        {
            if (_readyFlash[i] > 0f)
            {
                _readyFlash[i] = Mathf.Max(0f, _readyFlash[i] - dt);
                any = true;
            }
        }
        if (any) QueueRedraw();
    }

    private void EnsureLayout()
    {
        string classId = Game.I?.Data?.ClassId ?? "warrior";
        int count = DataRegistry.ActiveSkills(classId).Count;
        if (_skillRects.Length == 0 || _layoutClass != classId || _layoutActiveCount != count || _activeIndices.Length != Mathf.Clamp(count, 1, MaxHotkeySlots))
            RefreshLayout();
    }

    public override void _Draw()
    {
        EnsureLayout();
        var data = Game.I.Data;
        var player = Level != null && IsInstanceValid(Level) ? Level.Player : null;
        float t = Time.GetTicksMsec() / 1000f;

        // ---- bar background ----
        DrawRect(new Rect2(0, 2, 640, 58), new Color("#15121f"));
        DrawRect(new Rect2(0, 0, 640, 2), new Color("#0a0810"));
        DrawRect(new Rect2(0, 2, 640, 1), new Color("#3c3754"));
        DrawRect(new Rect2(0, 3, 640, 1), new Color("#201c30"));
        DrawRect(new Rect2(0, 59, 640, 1), new Color("#0a0810"));
        DrawRect(new Rect2(70, 8, 1, 46), new Color("#2a2638"));
        DrawRect(new Rect2(569, 8, 1, 46), new Color("#2a2638"));

        // ---- orbs ----
        float hpFrac = player != null ? Mathf.Clamp(player.Hp / player.MaxHp, 0f, 1f) : 1f;
        float mpFrac = player != null ? Mathf.Clamp(player.Mp / player.MaxMp, 0f, 1f) : 1f;
        DrawOrb(new Vector2(36, 31), 25f, hpFrac, new Color("#8a1a1e"), new Color("#d83a3a"), new Color("#f0705a"), t);
        DrawOrb(new Vector2(604, 31), 25f, mpFrac, new Color("#1e3a80"), new Color("#3a6ad0"), new Color("#6a9af0"), t);
        if (player != null)
        {
            UiKit.DrawText(this, $"{Mathf.CeilToInt(player.Hp)}/{Mathf.RoundToInt(player.MaxHp)}", 36, 30, Colors.White, 12, outline: true, align: 1);
            UiKit.DrawText(this, $"{Mathf.FloorToInt(player.Mp)}/{Mathf.RoundToInt(player.MaxMp)}", 604, 30, Colors.White, 12, outline: true, align: 1);
        }

        // ---- left info ----
        bool rushHud = Level != null && IsInstanceValid(Level) && Level.BossRushMode;
        if (rushHud)
        {
            UiKit.DrawText(this, $"试炼塔 · 第 {Level.RushWave} 波", 78, 8, new Color("#ff9a3c"), 12);
            UiKit.DrawText(this, $"用时 {Game.I.RushTime:0.0}s", 78, 23, UiKit.TextCol, 12);
        }
        else
        {
            UiKit.DrawText(this, $"第 {data.Depth} 层", 78, 8, UiKit.Gold, 12);
            var floorMod = Level != null && IsInstanceValid(Level) ? Level.Modifier : null;
            if (floorMod != null)
            {
                float fx = 78 + UiKit.TextSize($"第 {data.Depth} 层", 12).X + 4;
                UiKit.DrawText(this, $"· {floorMod.Name}", fx, 9, Color.FromHtml(string.IsNullOrEmpty(floorMod.Color) ? "#c8a860" : floorMod.Color), 10);
            }
            UiKit.DrawText(this, $"等级 {data.Level}", 78, 23, UiKit.TextCol, 12);
        }
        var coinIdx = DataRegistry.IconIndex["gold"];
        DrawTextureRectRegion(UiKit.Tex("items/items.png"), new Rect2(78, 38, 16, 16), new Rect2((coinIdx % 4) * 48, (coinIdx / 4) * 48, 48, 48));
        UiKit.DrawText(this, data.Gold.ToString(), 97, 40, UiKit.Gold, 12);
        UiKit.DrawText(this, $"烬{data.Embers}", 140, 40, new Color("#ffb070"), 12);

        // ---- difficulty badge (right side of the bar) ----
        var diff = Difficulty.Current;
        Color dcol = Color.FromHtml(string.IsNullOrEmpty(diff.Color) ? "#ffd84a" : diff.Color);
        UiKit.DrawText(this, diff.Name, 560, 8, dcol, 12, outline: true, align: 2);
        UiKit.DrawText(this, RightDepthLabel(rushHud, Level != null && IsInstanceValid(Level) ? Level.RushWave : 0, data.Depth),
            560, 22, UiKit.Muted, 12, outline: true, align: 2);

        // ---- xp bar ----
        var xpRect = _xpRect;
        DrawRect(new Rect2(xpRect.Position.X - 1, xpRect.Position.Y - 1, xpRect.Size.X + 2, xpRect.Size.Y + 2), new Color("#0a0810"));
        DrawRect(xpRect, new Color("#1c1830"));
        int need = SaveData.XpToNext(data.Level);
        float xpFrac = Mathf.Clamp(data.Xp / (float)need, 0f, 1f);
        DrawRect(new Rect2(xpRect.Position.X, xpRect.Position.Y, xpRect.Size.X * xpFrac, xpRect.Size.Y), new Color("#7c6ad8"));
        DrawRect(new Rect2(xpRect.Position.X, xpRect.Position.Y, xpRect.Size.X * xpFrac, 1), new Color("#b0a0ff"));
        UiKit.DrawText(this, $"经验 {data.Xp}/{need}", xpRect.Position.X + xpRect.Size.X / 2f, -4, UiKit.Muted, 12, align: 1);

        // ---- skill slots (class active skills only) ----
        for (int i = 0; i < _skillRects.Length && i < _activeIndices.Length; i++)
        {
            int idx = _activeIndices[i];
            if (idx < 0 || idx >= DataRegistry.Skills.Count) continue;
            var def = DataRegistry.Skills[idx];
            var r = _skillRects[i];
            int lvl = data.SkillLevel(def.Id);
            bool locked = lvl <= 0;
            float cd = player != null ? player.SkillCooldown(idx) : 0f;
            bool affordable = player == null || player.Mp >= def.MpCost * (1f + (player.Stats?.ManaCostPct ?? 0f) / 100f);
            UiKit.DrawBox(this, "ui/slot.png", r, 6);
            var icon = SkillIcons.Get(def);
            Color mod = locked ? new Color(0.32f, 0.3f, 0.4f, 1f) : (affordable ? Colors.White : new Color(0.5f, 0.55f, 0.8f, 1f));
            DrawTextureRect(icon, new Rect2(r.Position.X + 1, r.Position.Y + 1, 24, 24), false, mod);
            UiKit.DrawText(this, GameSettings.SkillKey(def), r.Position.X + 1, r.Position.Y - 3, locked ? UiKit.Muted : UiKit.Gold, 12, outline: true);
            if (locked)
            {
                UiKit.DrawText(this, $"{def.ReqLevel}", r.Position.X + 24, r.Position.Y + 10, new Color(0.6f, 0.55f, 0.62f), 12, outline: true, align: 2);
            }
            else if (lvl > 1)
            {
                UiKit.DrawText(this, lvl.ToString(), r.Position.X + 24, r.Position.Y + 10, UiKit.TextCol, 12, outline: true, align: 2);
            }
            // cooldown-ready ping: gold flash border + soft chime when a skill finishes cooling down
            if (i < _prevCd.Length)
            {
                if (!locked && def.Cooldown > 0.2f && _prevCd[i] > 0.02f && cd <= 0f && _readyFlash[i] <= 0f)
                {
                    _readyFlash[i] = 0.55f;
                    AudioManager.I?.PlaySfx("select", -13f, 0.03f);
                }
                _prevCd[i] = cd;
            }
            if (cd > 0f && def.Cooldown > 0f)
            {
                float f = Mathf.Clamp(cd / def.Cooldown, 0f, 1f);
                DrawRect(new Rect2(r.Position.X + 1, r.Position.Y + 1, r.Size.X - 2, (r.Size.Y - 2) * f), new Color(0f, 0f, 0f, 0.62f));
                UiKit.DrawText(this, cd.ToString("0.0"), r.Position.X + 13, r.Position.Y + 7, Colors.White, 12, outline: true, align: 1);
            }
            if (i < _readyFlash.Length && _readyFlash[i] > 0f)
            {
                float a = Mathf.Clamp(_readyFlash[i] / 0.55f, 0f, 1f);
                var fc = new Color(1f, 0.88f, 0.45f, a);
                DrawRect(new Rect2(r.Position.X - 2, r.Position.Y - 2, r.Size.X + 4, 2), fc);
                DrawRect(new Rect2(r.Position.X - 2, r.Position.Y + r.Size.Y, r.Size.X + 4, 2), fc);
                DrawRect(new Rect2(r.Position.X - 2, r.Position.Y - 2, 2, r.Size.Y + 4), fc);
                DrawRect(new Rect2(r.Position.X + r.Size.X, r.Position.Y - 2, 2, r.Size.Y + 4), fc);
            }
        }

        // ---- potion slot ----
        var potionRect = _potionRect;
        UiKit.DrawBox(this, "ui/slot.png", potionRect, 6);
        int pIdx = DataRegistry.IconIndex["potion_red"];
        DrawTextureRectRegion(UiKit.Tex("items/items.png"), new Rect2(potionRect.Position.X + 1, potionRect.Position.Y + 1, 24, 24), new Rect2((pIdx % 4) * 48, (pIdx / 4) * 48, 48, 48),
            data.Potions > 0 ? Colors.White : new Color(0.4f, 0.4f, 0.48f, 1f));
        UiKit.DrawText(this, "Q", potionRect.Position.X + 1, potionRect.Position.Y - 3, UiKit.Gold, 12, outline: true);
        UiKit.DrawText(this, data.Potions.ToString(), potionRect.Position.X + 24, potionRect.Position.Y + 10, Colors.White, 12, outline: true, align: 2);
        if (player != null && player.PotionCooldown > 0f)
            DrawRect(new Rect2(potionRect.Position.X + 1, potionRect.Position.Y + 1, potionRect.Size.X - 2, (potionRect.Size.Y - 2) * Mathf.Clamp(player.PotionCooldown, 0f, 1f)), new Color(0f, 0f, 0f, 0.55f));
    }

    /// <summary>Right-hand HUD status line: Boss Rush shows waves, the open world shows depth.</summary>
    public static string RightDepthLabel(bool rushHud, int wave, int depth)
        => rushHud ? $"第{Mathf.Max(1, wave)}波" : $"第{depth}层";

    private void DrawOrb(Vector2 c, float r, float frac, Color baseCol, Color midCol, Color lightCol, float t)
    {
        DrawCircle(c, r + 4, new Color("#0a0810"));
        DrawCircle(c, r + 3, new Color("#5c4a2a"));
        DrawArc(c, r + 2.5f, 0, Mathf.Tau, 48, new Color("#a58a4c"), 1.6f, true);
        DrawCircle(c, r + 1, new Color("#14111f"));
        DrawArc(c, r + 0.6f, 0, Mathf.Tau, 48, new Color("#0b0912"), 1.6f, true);

        int ri = (int)r - 1;
        float cx = Mathf.Round(c.X), cy = Mathf.Round(c.Y);
        float surfaceY = cy + ri - frac * (2 * ri);
        for (int yy = -ri; yy <= ri; yy++)
        {
            float py = cy + yy;
            if (py < surfaceY) continue;
            float halfW = Mathf.Sqrt(Mathf.Max(0f, ri * ri - yy * yy));
            float x0 = Mathf.Round(cx - halfW + 1);
            float w = Mathf.Round(cx + halfW) - x0;
            float depth = py - surfaceY;
            Color col;
            if (depth < 2.5f) col = lightCol;
            else if (depth < 7f) col = midCol;
            else if (py > cy + ri * 0.55f) col = baseCol;
            else col = midCol.Lerp(baseCol, 0.35f);
            if (Mathf.Abs(yy) > ri - 2) col = col.Darkened(0.35f);
            DrawRect(new Rect2(x0, py, w, 1), col);
        }
        if (frac > 0.04f && frac < 0.98f)
        {
            for (int x = -ri + 2; x <= ri - 2; x++)
            {
                float yy = surfaceY - cy + Mathf.Sin(x * 0.35f + t * 4f) * 1.1f;
                if (yy * yy + x * x < ri * ri) DrawRect(new Rect2(cx + x, Mathf.Round(surfaceY + yy - (surfaceY - cy)), 1, 1), new Color(1f, 1f, 1f, 0.35f));
            }
        }
        DrawRect(new Rect2(cx - ri * 0.55f, cy - ri * 0.62f, 2, 4), new Color(1f, 1f, 1f, 0.38f));
        DrawRect(new Rect2(cx - ri * 0.55f + 2, cy - ri * 0.62f - 1, 2, 2), new Color(1f, 1f, 1f, 0.3f));
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            EnsureLayout();
            var player = Level != null && IsInstanceValid(Level) ? Level.Player : null;
            if (player == null || player.Dead) return;
            Vector2 p = mb.Position;
            for (int i = 0; i < _skillRects.Length && i < _activeIndices.Length; i++)
            {
                if (_skillRects[i].HasPoint(p))
                {
                    Vector2 aim = player.Facing;
                    var e = Level.GetNearestEnemy(player.Position, 320f);
                    if (e != null) aim = e.Position - player.Position;
                    player.TryCastSkill(_activeIndices[i], player.Position + aim);
                    AcceptEvent();
                    return;
                }
            }
            if (_potionRect.HasPoint(p))
            {
                player.DrinkPotion();
                AcceptEvent();
            }
        }
    }
}

public partial class HudOverlay : Control
{
    public Hud Hud;
    public Level Level;
    private Enemy _hovered;
    private Enemy _lastHovered;

    /// <summary>Whether a world tile falls inside the follow-minimap window (1px per tile, view x view).</summary>
    public static bool MinimapCellVisible(int x, int y, int camX, int camY, int view)
        => x >= camX && x < camX + view && y >= camY && y < camY + view;

    /// <summary>Minimap caption: current open-world region name, or the isolated Boss Rush arena.</summary>
    public static string MapCaption(bool bossRush, int depth)
        => bossRush ? "试炼塔竞技场" : $"{WorldMap.RegionName(depth)} · M 总览";

    /// <summary>Whether the minimap should still advertise an interactive prop in the active region.</summary>
    public static bool PropMarkerVisible(WorldRegionSave save, string prop) => save == null || prop switch
    {
        "chest" => !save.ChestOpened,
        "shrine" => !save.ShrineUsed,
        "campfire" => !save.CampfireRested,
        "stele" => !save.SteleUsed,
        "champion" => !save.ChampionDefeated,
        "vault" => !save.VaultOpened,
        _ => true,
    };

    public override void _Process(double delta)
    {
        if (Level == null || !IsInstanceValid(Level) || Level.Player == null || !IsInstanceValid(Level.Player)) return;
        bool modal = Game.I.Ui != null && Game.I.Ui.IsModalOpen;
        Enemy h = modal ? null : Level.GetEnemyAt(Level.GetGlobalMousePosition());
        if (h != _lastHovered)
        {
            if (_lastHovered != null && IsInstanceValid(_lastHovered)) _lastHovered.Hovered = false;
            if (h != null) h.Hovered = true;
            _lastHovered = h;
            UpdateCursor(h != null);
        }
        _hovered = h;
    }

    private static bool _targetCursor;

    /// <summary>Swaps between the default and the combat-target cursor when hovering an enemy.</summary>
    private static void UpdateCursor(bool onEnemy)
    {
        if (_targetCursor == onEnemy) return;
        _targetCursor = onEnemy;
        Input.SetCustomMouseCursor(UiKit.Tex(onEnemy ? "ui/cursor_target.png" : "ui/cursor.png"), Input.CursorShape.Arrow, new Vector2(1, 1));
    }

    public override void _Draw()
    {
        if (Level == null || !IsInstanceValid(Level) || Level.Map == null) return;
        var map = Level.Map;
        var data = Game.I.Data;
        var player = Level.Player;

        // ---------------- low-health warning vignette ----------------
        if (player != null && IsInstanceValid(player) && !player.Dead && player.MaxHp > 0f && player.Hp / player.MaxHp < 0.25f)
        {
            float pulse = 0.6f + 0.4f * Mathf.Sin((float)Time.GetTicksMsec() / 170f);
            float a = 0.09f + 0.11f * pulse;
            for (int k = 0; k < 3; k++)
            {
                float w = 10f - k * 3f;
                var c = new Color(0.78f, 0.08f, 0.10f, a * (1f - k * 0.28f));
                DrawRect(new Rect2(k * 7f, 0, w, 360), c);
                DrawRect(new Rect2(640 - w - k * 7f, 0, w, 360), c);
                DrawRect(new Rect2(0, k * 7f, 640, w), c);
                DrawRect(new Rect2(0, 360 - w - k * 7f, 640, w), c);
            }
        }

        // ---------------- minimap ----------------
        float mx = 552, my = 8, ms = 80;
        DrawRect(new Rect2(mx, my, ms, ms), new Color(0.04f, 0.03f, 0.07f, 0.8f));
        DrawRect(new Rect2(mx, my, ms, 1), new Color("#4a4560"));
        DrawRect(new Rect2(mx, my + ms - 1, ms, 1), new Color("#4a4560"));
        DrawRect(new Rect2(mx, my, 1, ms), new Color("#4a4560"));
        DrawRect(new Rect2(mx + ms - 1, my, 1, ms), new Color("#4a4560"));
        // open world: 1px-per-tile window centred on the hero (no floor teleport)
        var pc0 = player != null && IsInstanceValid(player) ? map.WorldToCell(player.Position) : map.StartCell;
        int view = (int)ms;
        int camX = pc0.X - view / 2, camY = pc0.Y - view / 2;
        int ox = (int)mx - camX, oy = (int)my - camY;
        var floorCol = new Color(0.36f, 0.34f, 0.48f, 0.95f);
        var wallCol = new Color(0.16f, 0.14f, 0.24f, 0.9f);
        for (int gy = Mathf.Max(0, camY); gy < Mathf.Min(map.H, camY + view); gy++)
        {
            for (int gx = Mathf.Max(0, camX); gx < Mathf.Min(map.W, camX + view); gx++)
            {
                if (!map.Explored[gx, gy]) continue;
                byte t = map.Tiles[gx, gy];
                if (t == 1) DrawRect(new Rect2(ox + gx, oy + gy, 1, 1), floorCol);
                else if (t == 2) DrawRect(new Rect2(ox + gx, oy + gy, 1, 1), wallCol);
            }
        }
        // Markers only draw when their tile is explored AND inside the 80x80 follow window;
        // explored tiles far from the hero must not be painted outside the minimap frame.
        bool Seen(int x, int y) => map.InBounds(x, y) && map.Explored[x, y]
            && MinimapCellVisible(x, y, camX, camY, view);
        // gate to the next region
        if (Seen(map.StairsCell.X, map.StairsCell.Y))
            DrawRect(new Rect2(ox + map.StairsCell.X - 1, oy + map.StairsCell.Y - 1, 3, 3), Level.BossLock ? new Color("#b04a4a") : new Color("#ffd84a"));
        // Interactive prop markers reflect the active region's consumed state, so opened chests,
        // spent shrines and rested campfires stop advertising themselves on the follow minimap.
        var regionSave = Level.BossRushMode ? null : map.RegionSave(map.ActiveDepth);
        // chest
        if (map.ChestCell.HasValue && PropMarkerVisible(regionSave, "chest")
            && Seen(map.ChestCell.Value.X, map.ChestCell.Value.Y))
            DrawRect(new Rect2(ox + map.ChestCell.Value.X, oy + map.ChestCell.Value.Y, 2, 2), new Color("#5ad8e0"));
        // shrine (purple)
        if (map.ShrineCell.HasValue && PropMarkerVisible(regionSave, "shrine")
            && Seen(map.ShrineCell.Value.X, map.ShrineCell.Value.Y))
            DrawRect(new Rect2(ox + map.ShrineCell.Value.X, oy + map.ShrineCell.Value.Y, 2, 2), new Color("#c58cff"));
        // vow stele (rose, 3x3) — hidden once activated/cleared
        if (map.SteleCell.HasValue && PropMarkerVisible(regionSave, "stele")
            && Seen(map.SteleCell.Value.X, map.SteleCell.Value.Y))
            DrawRect(new Rect2(ox + map.SteleCell.Value.X - 1, oy + map.SteleCell.Value.Y - 1, 3, 3), new Color("#ff5a7a"));
        // gather nodes of the active region (kind-coloured dots; collected nodes stay hidden)
        if (!Level.BossRushMode)
        {
            var activeReg = map.Region(map.ActiveDepth);
            var spots = activeReg?.Local?.GatherSpots;
            if (spots != null)
            {
                for (int i = 0; i < spots.Count; i++)
                {
                    if (regionSave?.GatheredNodes != null && regionSave.GatheredNodes.Contains(i)) continue;
                    var wc = activeReg.LocalToWorld(spots[i].Cell);
                    if (!Seen(wc.X, wc.Y)) continue;
                    var gc = spots[i].Kind == 0 ? new Color("#ffe066") : spots[i].Kind == 1 ? new Color("#ff9a3c") : new Color("#8ae06a");
                    DrawRect(new Rect2(ox + wc.X, oy + wc.Y, 2, 2), gc);
                }
            }
        }
        // bounty champion (orange-red 3x3) — hidden once defeated
        if (map.ChampionCell.HasValue && PropMarkerVisible(regionSave, "champion")
            && Seen(map.ChampionCell.Value.X, map.ChampionCell.Value.Y))
            DrawRect(new Rect2(ox + map.ChampionCell.Value.X - 1, oy + map.ChampionCell.Value.Y - 1, 3, 3), new Color("#ff5a3c"));
        // sealed vault: gold once its key is ready, dull bronze while locked
        if (map.VaultCell.HasValue && PropMarkerVisible(regionSave, "vault")
            && Seen(map.VaultCell.Value.X, map.VaultCell.Value.Y))
        {
            bool ready = regionSave != null && regionSave.ChampionDefeated;
            DrawRect(new Rect2(ox + map.VaultCell.Value.X - 1, oy + map.VaultCell.Value.Y - 1, 3, 3),
                ready ? new Color("#ffd45a") : new Color("#9a7a4a"));
        }
        // offering altar (green) & campfire (orange)
        if (map.AltarCell.HasValue && Seen(map.AltarCell.Value.X, map.AltarCell.Value.Y))
            DrawRect(new Rect2(ox + map.AltarCell.Value.X, oy + map.AltarCell.Value.Y, 2, 2), new Color("#5ae06a"));
        if (map.CampfireCell.HasValue && PropMarkerVisible(regionSave, "campfire")
            && Seen(map.CampfireCell.Value.X, map.CampfireCell.Value.Y))
            DrawRect(new Rect2(ox + map.CampfireCell.Value.X, oy + map.CampfireCell.Value.Y, 2, 2), new Color("#ff9a3c"));
        // NPCs: cyan dots; pulsing gold marker when they offer or accept a quest
        foreach (var n in Level.Npcs)
        {
            if (!IsInstanceValid(n)) continue;
            var nc = map.WorldToCell(n.Position);
            if (!Seen(nc.X, nc.Y)) continue;
            if (Story.HasTurnin(n) || Story.HasOffer(n))
            {
                DrawRect(new Rect2(ox + nc.X - 1, oy + nc.Y - 1, 3, 3), new Color("#ffd84a"));
                DrawRect(new Rect2(ox + nc.X, oy + nc.Y, 1, 1), new Color("#fff8d0"));
            }
            else
            {
                DrawRect(new Rect2(ox + nc.X, oy + nc.Y, 2, 2), new Color("#6ad8e8"));
            }
        }
        // enemies
        foreach (var e in Level.Enemies)
        {
            if (!IsInstanceValid(e) || e.Dead) continue;
            var c = map.WorldToCell(e.Position);
            if (!Seen(c.X, c.Y)) continue;
            if (e.IsBoss) DrawRect(new Rect2(ox + c.X - 1, oy + c.Y - 1, 3, 3), new Color("#ff7a2c"));
            else if (e.Elite) DrawRect(new Rect2(ox + c.X, oy + c.Y, 2, 2), new Color("#ffb020"));
            else DrawRect(new Rect2(ox + c.X, oy + c.Y, 1, 1), new Color("#e05050"));
        }
        // player
        if (player != null && IsInstanceValid(player))
        {
            DrawRect(new Rect2(mx + view / 2f - 1, my + view / 2f - 1, 3, 3), new Color("#0a0810"));
            DrawRect(new Rect2(mx + view / 2f, my + view / 2f, 1, 1), new Color("#fff2a0"));
        }
        UiKit.DrawText(this, MapCaption(Level.BossRushMode, Level.Depth), mx + ms / 2, my + ms + 2, UiKit.Muted, 10, align: 1);

        // ---------------- quest tracker (top-left, anchored near the top) ----------------
        float questBottom = DrawQuestTracker(data, 6f);

        // ---------------- messages (below the quest tracker) ----------------
        float y = questBottom + 4f;
        foreach (var m in Hud.Messages)
        {
            float a = m.Age > 5.5f ? Mathf.Clamp(1f - (m.Age - 5.5f) / 1.5f, 0f, 1f) : 1f;
            UiKit.DrawText(this, m.Text, 8, y, new Color(m.Color.R, m.Color.G, m.Color.B, a), 10, outline: true);
            y += 12;
        }

        // ---------------- boss bar ----------------
        var boss = Level.Boss;
        if (boss != null && IsInstanceValid(boss) && !boss.Dead && boss.Aggro)
        {
            float w = 220, bx = 320 - w / 2, by = 34;
            UiKit.DrawText(this, boss.DisplayName, 320, 14, new Color("#ff9a3c"), 12, outline: true, align: 1);
            DrawRect(new Rect2(bx - 1, by - 1, w + 2, 10), new Color(0.04f, 0.03f, 0.06f, 0.92f));
            DrawRect(new Rect2(bx, by, w, 8), new Color(0.2f, 0.08f, 0.12f, 1f));
            float frac = Mathf.Clamp(boss.Hp / boss.MaxHp, 0f, 1f);
            DrawRect(new Rect2(bx, by, w * frac, 8), new Color("#b84ad0"));
            DrawRect(new Rect2(bx, by, w * frac, 2), new Color(1f, 1f, 1f, 0.25f));
        }
        else
        {
            // target info
            Enemy target = _hovered;
            if (target == null && player != null && IsInstanceValid(player) && player.AttackTarget != null && IsInstanceValid(player.AttackTarget) && !player.AttackTarget.Dead)
                target = player.AttackTarget;
            if (target != null && IsInstanceValid(target) && !target.Dead && !target.IsBoss)
            {
                float w = 130, bx = 320 - w / 2, by = 24;
                UiKit.DrawText(this, target.DisplayName, 320, 6, target.NameColor, 12, outline: true, align: 1);
                DrawRect(new Rect2(bx - 1, by - 1, w + 2, 7), new Color(0.04f, 0.03f, 0.06f, 0.9f));
                DrawRect(new Rect2(bx, by, w, 5), new Color(0.2f, 0.08f, 0.1f, 1f));
                float frac = Mathf.Clamp(target.Hp / target.MaxHp, 0f, 1f);
                DrawRect(new Rect2(bx, by, w * frac, 5), target.Elite ? new Color("#ff9a3c") : new Color("#d83a3a"));
            }
        }

        // ---------------- achievement toast (top-right) ----------------
        if (Hud != null && Hud.ToastVisible) Hud.DrawToast(this);

        // ---------------- low hp vignette ----------------
        if (player != null && IsInstanceValid(player) && !player.Dead)
        {
            float frac = player.Hp / player.MaxHp;
            if (frac < 0.3f)
            {
                float a = (0.3f - frac) / 0.3f * (0.35f + 0.15f * Mathf.Sin(Time.GetTicksMsec() / 180f));
                DrawRect(new Rect2(0, 0, 640, 5), new Color(0.8f, 0.05f, 0.05f, a));
                DrawRect(new Rect2(0, 355, 640, 5), new Color(0.8f, 0.05f, 0.05f, a));
                DrawRect(new Rect2(0, 5, 5, 350), new Color(0.8f, 0.05f, 0.05f, a));
                DrawRect(new Rect2(635, 5, 5, 350), new Color(0.8f, 0.05f, 0.05f, a));
            }
        }
    }

    /// <summary>Draws the active quest tracker starting at <paramref name="startY"/>; returns the next free Y.</summary>
    private float DrawQuestTracker(SaveData data, float startY = 6f)
    {
        if (data == null) return startY;
        var shown = new System.Collections.Generic.List<(QuestDef q, string state, string line)>();
        string mainId = null;
        foreach (var q in DataRegistry.StoryData.Quests ?? new System.Collections.Generic.List<QuestDef>())
        {
            if (q == null) continue;
            string st = Story.QuestState(q.Id);
            if (st != "active" && st != "ready") continue;
            if (q.Type == "main" && mainId == null) mainId = q.Id;
            if (shown.Count >= 3) continue;
            if (q.Type != "main" && shown.Exists(x => x.q.Id == q.Id)) continue;
            shown.Add((q, st, null));
        }
        // mainline first, then side/class (up to 2)
        var ordered = new System.Collections.Generic.List<(QuestDef q, string st)>();
        if (mainId != null)
        {
            var mq = DataRegistry.Quest(mainId);
            ordered.Add((mq, Story.QuestState(mainId)));
        }
        int extra = 0;
        foreach (var q in DataRegistry.StoryData.Quests ?? new System.Collections.Generic.List<QuestDef>())
        {
            if (q == null || q.Type == "main") continue;
            string st = Story.QuestState(q.Id);
            if (st != "active" && st != "ready") continue;
            if (extra >= 2) break;
            ordered.Add((q, st));
            extra++;
        }
        float y = startY;
        float flash = Hud != null ? Hud.QuestFlash : 0f;
        if (ordered.Count == 0)
        {
            UiKit.DrawText(this, "J 任务日志", 8, y, new Color(0.34f, 0.32f, 0.42f), 10, outline: true);
            return y + 10f;
        }
        foreach (var (q, st) in ordered)
        {
            string target = "";
            string progress = "";
            if (q.Objectives != null && q.Objectives.Count > 0)
            {
                var od = q.Objectives[0];
                if (od != null)
                {
                    target = od.Desc ?? "";
                    if (od.Type != "equip" && od.Type != "skill" && od.Type != "level")
                    {
                        int prog = Story.ObjectiveProgress(q, 0, od);
                        int need = Mathf.Max(1, od.Count);
                        progress = $" ({prog}/{need})";
                    }
                }
            }
            string line = (st == "ready" ? "◆ " : "◆ ") + q.Name + (string.IsNullOrEmpty(target) ? "" : " · " + target) + progress + (st == "ready" ? " ?" : "");
            Color c = q.Type == "main" ? new Color("#ffd84a") : new Color("#b0acc0");
            if (flash > 0f && Mathf.Sin(flash * 40f) > 0f) c = c.Lerp(Colors.White, 0.6f);
            UiKit.DrawText(this, line, 8, y, c, 10, outline: true);
            y += 12f;
        }
        return y;
    }
}
