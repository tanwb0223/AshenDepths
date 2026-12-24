using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace AshenDepths;

/// <summary>Command-line driven automation for testing / screenshots. Inactive during normal play.</summary>
public partial class DevHarness : Node
{
    private readonly List<(float t, string what)> _events = new();
    private readonly List<float> _shots = new();
    private readonly List<string> _shotPaths = new();
    private float _t;
    private float _quitAt = -1f;
    private bool _bot;
    private float _botTimer;
    private float _castTimer;
    private int _shotIndex;
    private bool _started;
    private float _startAt = 0.4f;
    private string _shotDir = "";
    private float _botMoveTimer;
    private int _devDepth = 1;
    private bool _give;

    public static string[] Args()
    {
        var list = new List<string>();
        list.AddRange(OS.GetCmdlineArgs());
        list.AddRange(OS.GetCmdlineUserArgs());
        return list.ToArray();
    }

    public static bool HasArgs()
    {
        var args = Args();
        return args.Contains("--autostart") || args.Contains("--bot") || args.Contains("--shots") || args.Contains("--ui") || args.Contains("--quit");
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var a in Args())
        {
            if (a == "--bot") _bot = true;
            if (a == "--autostart") _events.Add((_startAt, "start"));
            if (a == "--give") _give = true;
            if (a == "--continue") _events.Add((_startAt, "continue"));
            if (a.StartsWith("--hover=")) _events.Add((0.1f, "hover:" + a.Substring(8)));
            if (a.StartsWith("--dieat=") && float.TryParse(a.Substring(8), NumberStyles.Float, CultureInfo.InvariantCulture, out float dt2)) _events.Add((dt2, "die"));
            if (a.StartsWith("--saveat=") && float.TryParse(a.Substring(9), NumberStyles.Float, CultureInfo.InvariantCulture, out float sv)) _events.Add((sv, "save"));
            if (a.StartsWith("--descendat=") && float.TryParse(a.Substring(12), NumberStyles.Float, CultureInfo.InvariantCulture, out float dv)) _events.Add((dv, "descend"));
            if (a.StartsWith("--depth=")) int.TryParse(a.Substring(8), out _devDepth);
            if (a.StartsWith("--mouse="))
            {
                var parts = a.Substring(8).Split('@');
                if (parts.Length == 2) _events.Add((float.Parse(parts[1], CultureInfo.InvariantCulture), "mouse:" + parts[0]));
            }
            if (a.StartsWith("--shots="))
            {
                foreach (var s in a.Substring(8).Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) _shots.Add(v);
            }
            if (a.StartsWith("--shotdir=")) _shotDir = a.Substring(10);
            if (a.StartsWith("--quit=") && float.TryParse(a.Substring(7), NumberStyles.Float, CultureInfo.InvariantCulture, out float q)) _quitAt = q;
            if (a.StartsWith("--ui="))
            {
                foreach (var part in a.Substring(5).Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = part.Split('@');
                    if (kv.Length == 2 && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float t))
                        _events.Add((t, "ui:" + kv[0]));
                }
            }
            if (a.StartsWith("--cast="))
            {
                foreach (var part in a.Substring(7).Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = part.Split('@');
                    if (kv.Length == 2 && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float t))
                        _events.Add((t, "cast:" + kv[0]));
                }
            }
            if (a.StartsWith("--kill="))
            {
                foreach (var part in a.Substring(7).Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out float t)) _events.Add((t, "killall"));
            }
            if (a.StartsWith("--tp="))
            {
                _events.Add((1.0f, "tp:" + a.Substring(5)));
            }
        }
        _events.Sort((x, y) => x.t.CompareTo(y.t));
        if (_shots.Count > 0 && string.IsNullOrEmpty(_shotDir)) _shotDir = "user://";
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;

        while (_events.Count > 0 && _t >= _events[0].t)
        {
            var ev = _events[0];
            _events.RemoveAt(0);
            RunEvent(ev.what);
        }

        if (_bot) BotUpdate(dt);

        if (_shotIndex < _shots.Count && _t >= _shots[_shotIndex])
        {
            _shotIndex++;
            try
            {
                var img = GetViewport().GetTexture().GetImage();
                string path = _shotDir.TrimEnd('/') + $"/shot_{_shotIndex:00}.png";
                img.SavePng(path);
                GD.Print("SHOT " + path);
            }
            catch (Exception e)
            {
                GD.PrintErr("shot failed: " + e.Message);
            }
        }

        if (_quitAt > 0 && _t >= _quitAt)
        {
            Summary("before-quit");
            GD.Print("DEV_QUIT");
            GetTree().Quit();
        }
    }

    private void RunEvent(string what)
    {
        GD.Print("EVENT " + what + " @" + _t.ToString("0.00"));
        if (what == "start")
        {
            _started = true;
            Game.I.StartNewGame();
            if (_give) GiveTestItems();
            if (_devDepth > 1)
            {
                Game.I.Data.Depth = _devDepth;
                Game.I.Data.FloorSeed = 424242 + _devDepth;
                Game.I.EnterFloor(_devDepth);
            }
        }
        else if (what == "continue")
        {
            Game.I.ContinueGame();
            Summary("after-continue");
        }
        else if (what == "save")
        {
            Game.I.Save();
            Summary("after-save");
        }
        else if (what == "descend")
        {
            Game.I.Level?.TryUseStairs();
            Summary("after-descend");
        }
        else if (what.StartsWith("hover:"))
        {
            var parts = what.Substring(6).Split(':');
            InventoryPanel.DebugHoverInv = parts.Length >= 2 && parts[0] == "inv" && int.TryParse(parts[1], out int hi) ? hi : -1;
            InventoryPanel.DebugHoverEquip = parts.Length >= 2 && parts[0] == "eq" && int.TryParse(parts[1], out int he) ? he : -1;
            InventoryPanel.DebugMouse = new Vector2(290, 92);
        }
        else if (what == "die")
        {
            var lv = Game.I.Level;
            if (lv != null && lv.Player != null) lv.Player.TakeDamage(999999f, DamageType.Physical, lv.Depth);
        }
        else if (what.StartsWith("mouse:"))
        {
            var xy = what.Substring(6).Split(',');
            if (xy.Length == 2 &&
                float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float mx) &&
                float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float my))
            {
                float ratio = GetWindow().Size.X / 640f;
                Input.WarpMouse(new Vector2(mx * ratio, my * ratio));
            }
        }
        else if (what.StartsWith("ui:"))
        {
            string panel = what.Substring(3);
            var ui = Game.I.Ui;
            ui.CloseAllPanels();
            if (panel == "inv") ui.Inventory.Visible = true;
            else if (panel == "char") ui.Character.Visible = true;
            else if (panel == "skill") ui.Skills.Visible = true;
            else if (panel == "pause") ui.OpenPause();
            else if (panel == "resume") ui.Resume();
        }
        else if (what.StartsWith("cast:"))
        {
            var level = Game.I.Level;
            if (level != null && level.Player != null)
            {
                int idx = int.Parse(what.Substring(5));
                var e = level.GetNearestEnemy(level.Player.Position, 400f);
                Vector2 aim = e != null ? e.Position : level.Player.Position + level.Player.Facing * 80f;
                level.Player.TryCastSkill(idx, aim);
            }
        }
        else if (what == "killall")
        {
            var level = Game.I.Level;
            if (level != null)
            {
                foreach (var e in level.Enemies.ToArray())
                {
                    if (IsInstanceValid(e) && !e.Dead && !e.IsBoss) e.TakeDamage(99999f, DamageType.Physical, level.Player, false, false);
                }
            }
        }
        else if (what.StartsWith("tp:"))
        {
            var level = Game.I.Level;
            if (level != null && level.Player != null)
            {
                string which = what.Substring(3);
                if (which == "boss" && level.Boss != null && IsInstanceValid(level.Boss))
                    level.Player.Position = level.Boss.Position + new Vector2(0, 60);
                else if (which == "stairs")
                    level.Player.Position = level.Map.CellCenter(level.Map.StairsCell) + new Vector2(0, 30);
            }
        }
    }

    private void Summary(string tag)
    {
        var d = Game.I.Data;
        var p = Game.I.Level != null && IsInstanceValid(Game.I.Level) ? Game.I.Level.Player : null;
        string eq = "";
        foreach (var slot in SaveData.EquipSlots)
            if (d.Equipment.TryGetValue(slot, out var it) && it != null) eq += $"{slot}={it.DisplayName}({it.Rarity}),";
        GD.Print($"SUMMARY[{tag}] depth={d.Depth} lvl={d.Level} xp={d.Xp} stat={d.StatPoints} skillPts={d.SkillPoints} gold={d.Gold} potions={d.Potions} inv={d.Inventory.Count} hp={(p != null ? $"{p.Hp:0}/{p.MaxHp:0}" : "-")} kills={d.Kills} eq[{eq}]");
    }

    private void GiveTestItems()
    {
        var data = Game.I.Data;
        data.Level = 6;
        data.StatPoints = 15;
        data.SkillPoints = 3;
        data.Gold = 245;
        data.Potions = 4;
        data.Skills["whirlwind"] = 1;
        data.Skills["cleave"] = 3;
        var rng = new Rng(99);
        data.Inventory.Clear();
        data.Inventory.Add(ItemGenerator.Create("sword_long", 6, ItemRarity.Magic, rng));
        data.Inventory.Add(ItemGenerator.Create("armor_chain", 6, ItemRarity.Rare, rng));
        data.Inventory.Add(ItemGenerator.Create("helm_iron", 5, ItemRarity.Magic, rng));
        var ringDef = DataRegistry.Uniques.Find(u => u.Id == "ember_ring");
        if (ringDef != null) data.Inventory.Add(ItemGenerator.MakeUnique(ringDef, rng));
        data.Inventory.Add(ItemGenerator.Create("boots_leather", 5, ItemRarity.Rare, rng));
        data.Inventory.Add(ItemGenerator.Create("axe_battle", 7, ItemRarity.Magic, rng));
        data.Inventory.Add(ItemGenerator.Create("ring_bronze", 4, ItemRarity.Magic, rng));
        data.Inventory.Add(ItemGenerator.Create("amulet_bone", 5, ItemRarity.Rare, rng));
        data.Inventory.Add(ItemGenerator.Create("gloves_leather", 4, ItemRarity.Magic, rng));
        data.Inventory.Add(ItemGenerator.Create("shield_iron", 6, ItemRarity.Magic, rng));
        data.Equipment["weapon"] = ItemGenerator.Create("sword_short", 5, ItemRarity.Rare, rng);
        data.Equipment["armor"] = ItemGenerator.Create("armor_leather", 4, ItemRarity.Magic, rng);
        data.Equipment["boots"] = ItemGenerator.Create("boots_leather", 4, ItemRarity.Normal, rng);
        data.Equipment["belt"] = ItemGenerator.Create("belt_sash", 4, ItemRarity.Normal, rng);
        if (Game.I.Level != null && Game.I.Level.Player != null) Game.I.Level.Player.RecalcStats(full: true);
    }

    private void BotUpdate(float dt)
    {
        if (!Game.I.InGame || Game.I.Level == null || !IsInstanceValid(Game.I.Level)) return;
        var level = Game.I.Level;
        var p = level.Player;
        if (p == null || !IsInstanceValid(p) || p.Dead) return;
        _botTimer -= dt;
        if (_botTimer > 0) return;
        _botTimer = 0.25f;

        if (p.Hp < p.MaxHp * 0.45f && Game.I.Data.Potions > 0) p.DrinkPotion();

        var e = level.GetNearestEnemy(p.Position, 380f);
        if (e != null)
        {
            if (p.AttackTarget != e) p.SetAttackTarget(e);
            float d = p.Position.DistanceTo(e.Position);
            if (d < 150f)
            {
                if (p.SkillCooldown(1) <= 0 && p.Mp >= DataRegistry.Skills[1].MpCost && d > 40f) p.TryCastSkill(1, e.Position);
                else if (d < 55f && p.SkillCooldown(0) <= 0 && p.Mp >= DataRegistry.Skills[0].MpCost) p.TryCastSkill(0, e.Position);
            }
        }
        else
        {
            // walk toward stairs or explore
            _botMoveTimer -= 0.25f;
            if (_botMoveTimer <= 0)
            {
                _botMoveTimer = 1.5f;
                if (!level.BossLock)
                    p.MoveTo(level.Map.CellCenter(level.Map.StairsCell));
                else
                {
                    // move toward nearest room center that is not start
                    var map = level.Map;
                    var room = map.RoomAtWorld(p.Position);
                    Vector2I target = map.StairsCell;
                    float best = float.MaxValue;
                    foreach (var r in map.Rooms)
                    {
                        if (r.Kind == "start") continue;
                        Vector2 c = map.CellCenter(new Vector2I(r.CX, r.CY));
                        float dd = c.DistanceTo(p.Position);
                        if (dd > 60f && dd < best && dd < 500f) { best = dd; target = new Vector2I(r.CX, r.CY); }
                    }
                    p.MoveTo(map.CellCenter(target));
                }
            }
        }
    }
}
