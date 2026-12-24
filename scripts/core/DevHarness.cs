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
    private float _t;
    private float _quitAt = -1f;
    private bool _bot;
    private float _botTimer;
    private int _shotIndex;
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
        foreach (var a in Args())
        {
            if (a == "--autostart" || a == "--bot" || a == "--continue" || a == "--give" || a == "--smoke") return true;
            if (a.StartsWith("--shots=") || a.StartsWith("--shotdir=") || a.StartsWith("--ui=") || a.StartsWith("--quit=") ||
                a.StartsWith("--depth=") || a.StartsWith("--hover=") || a.StartsWith("--cast=") ||
                a.StartsWith("--kill=") || a.StartsWith("--tp=") || a.StartsWith("--dieat=") ||
                a.StartsWith("--saveat=") || a.StartsWith("--descendat=") || a.StartsWith("--mouse=") ||
                a.StartsWith("--click=") || a.StartsWith("--drag=") || a.StartsWith("--key=")) return true;
        }
        return false;
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var a in Args())
        {
            if (a == "--bot") _bot = true;
            if (a == "--autostart") _events.Add((_startAt, "start"));
            if (a == "--smoke")
            {
                _events.Add((_startAt, "start"));
                _events.Add((_startAt + 0.4f, "smoke"));
            }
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
            if (a.StartsWith("--click="))
            {
                foreach (var part in a.Substring(8).Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    int at = part.LastIndexOf('@');
                    if (at > 0 && float.TryParse(part.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float t))
                        _events.Add((t, "click:" + part.Substring(0, at)));
                }
            }
            if (a.StartsWith("--drag="))
            {
                foreach (var part in a.Substring(7).Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    int at = part.LastIndexOf('@');
                    if (at > 0 && float.TryParse(part.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float t))
                        _events.Add((t, "drag:" + part.Substring(0, at)));
                }
            }
            if (a.StartsWith("--key="))
            {
                foreach (var part in a.Substring(6).Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    int at = part.LastIndexOf('@');
                    if (at > 0 && float.TryParse(part.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float t))
                        _events.Add((t, "key:" + part.Substring(0, at)));
                }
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
            _quitAt = -1f;
            Summary("before-quit");
            GD.Print("DEV_QUIT");
            Game.I.QuitGame(save: false, exitCode: _smokeFail > 0 ? 1 : 0);
        }
    }

    private void RunEvent(string what)
    {
        GD.Print("EVENT " + what + " @" + _t.ToString("0.00"));
        if (what == "start")
        {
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
                Vector2 wp = ToWindow(new Vector2(mx, my));
                Input.WarpMouse(wp);
            }
        }
        else if (what.StartsWith("click:"))
        {
            if (TryParsePoint(what.Substring(6), out float cx, out float cy))
            {
                Vector2 wp = ToWindow(new Vector2(cx, cy));
                Input.WarpMouse(wp);
                SendMouseMotion(wp, false);
                SendMouseButton(wp, true);
                AddEvent(_t + 0.08f, $"release:{cx},{cy}");
            }
        }
        else if (what.StartsWith("release:"))
        {
            if (TryParsePoint(what.Substring(8), out float rx, out float ry))
            {
                Vector2 wp = ToWindow(new Vector2(rx, ry));
                Input.WarpMouse(wp);
                SendMouseMotion(wp, false);
                SendMouseButton(wp, false);
            }
        }
        else if (what.StartsWith("moveto:"))
        {
            if (TryParsePoint(what.Substring(7), out float mx2, out float my2))
            {
                Vector2 wp = ToWindow(new Vector2(mx2, my2));
                Input.WarpMouse(wp);
                SendMouseMotion(wp, true);
            }
        }
        else if (what.StartsWith("drag:"))
        {
            var p = what.Substring(5).Split(',');
            if (p.Length == 4 &&
                float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x1) &&
                float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y1) &&
                float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x2) &&
                float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float y2))
            {
                Vector2 a = ToWindow(new Vector2(x1, y1));
                Input.WarpMouse(a);
                SendMouseMotion(a, false);
                SendMouseButton(a, true);
                AddEvent(_t + 0.06f, $"moveto:{x2},{y2}");
                AddEvent(_t + 0.12f, $"release:{x2},{y2}");
            }
        }
        else if (what.StartsWith("key:"))
        {
            string name = what.Substring(4).ToLowerInvariant();
            Key key = name == "esc" || name == "escape" ? Key.Escape : name == "space" ? Key.Space : Key.None;
            if (key != Key.None)
            {
                SendKey(key, true);
                AddEvent(_t + 0.05f, "keyup:" + name);
            }
        }
        else if (what.StartsWith("keyup:"))
        {
            string name = what.Substring(6).ToLowerInvariant();
            Key key = name == "esc" || name == "escape" ? Key.Escape : name == "space" ? Key.Space : Key.None;
            if (key != Key.None) SendKey(key, false);
        }
        else if (what.StartsWith("ui:"))
        {
            string panel = what.Substring(3);
            var ui = Game.I.Ui;
            ui.CloseAllPanels();
            if (panel == "inv") ui.Inventory.Visible = true;
            else if (panel == "char") ui.Character.Visible = true;
            else if (panel == "skill") ui.Skills.Visible = true;
            else if (panel == "craft") ui.Craft.Visible = true;
            else if (panel == "settings") ui.OpenSettings();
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
        else if (what == "smoke")
        {
            // Built-in end-to-end smoke test: start a run, open/close every panel,
            // exercise combat, loot, save/load, descend and retry. Prints PASS/FAIL lines.
            RunSmokeTest();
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

    private void AddEvent(float t, string what)
    {
        _events.Add((t, what));
        _events.Sort((x, y) => x.t.CompareTo(y.t));
    }

    private static bool TryParsePoint(string s, out float x, out float y)
    {
        x = y = 0f;
        var xy = s.Split(',');
        return xy.Length == 2 &&
               float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
               float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y);
    }

    private Vector2 ToWindow(Vector2 basePos)
    {
        // Map 640x360 viewport coordinates to window pixels, taking the integer-scale
        // letterboxing offset into account (the viewport is centered in the window).
        Vector2 win = GetWindow().Size;
        float scale = Mathf.Min(win.X / 640f, win.Y / 360f);
        scale = Mathf.Max(0.01f, Mathf.Floor(scale));
        Vector2 offset = (win - new Vector2(640f, 360f) * scale) * 0.5f;
        return offset + basePos * scale;
    }

    private static void SendMouseMotion(Vector2 pos, bool leftDown)
    {
        Input.ParseInputEvent(new InputEventMouseMotion
        {
            Position = pos,
            GlobalPosition = pos,
            ButtonMask = leftDown ? MouseButtonMask.Left : 0,
        });
    }

    private static void SendKey(Key key, bool pressed)
    {
        Input.ParseInputEvent(new InputEventKey
        {
            Keycode = key,
            PhysicalKeycode = key,
            Pressed = pressed,
        });
    }

    private static void SendMouseButton(Vector2 pos, bool pressed)
    {
        Input.ParseInputEvent(new InputEventMouseButton
        {
            Position = pos,
            GlobalPosition = pos,
            ButtonIndex = MouseButton.Left,
            ButtonMask = pressed ? MouseButtonMask.Left : 0,
            Pressed = pressed,
        });
    }

    private int _smokePass, _smokeFail;

    private void Check(bool cond, string label)
    {
        if (cond) { _smokePass++; GD.Print("SMOKE PASS " + label); }
        else { _smokeFail++; GD.PrintErr("SMOKE FAIL " + label); }
    }

    private void RunSmokeTest()
    {
        var g = Game.I;
        var ui = g.Ui;
        Check(g.InGame && g.Level != null && g.Level.Player != null, "level+player created");
        if (g.Level == null || g.Level.Player == null) return;
        var lv = g.Level;
        var p = lv.Player;

        // every skill hotkey maps to a skill definition
        Check(DataRegistry.SkillIndexByKey.Count == DataRegistry.Skills.Count, "skill hotkeys mapped");

        // panels open/close
        ui.Inventory.Visible = true;
        Check(ui.IsModalOpen, "inventory is modal");
        ui.CloseAllPanels();
        Check(!ui.IsModalOpen, "panels closed");

        // stats recompute stays consistent
        p.RecalcStats(false);
        Check(p.MaxHp > 0f && p.MaxMp > 0f, "stats valid");

        // combat: kill every non-boss enemy and verify xp/loot handling does not throw
        int before = g.Data.Kills;
        foreach (var e in lv.Enemies.ToArray())
            if (IsInstanceValid(e) && !e.Dead && !e.IsBoss) e.TakeDamage(99999f, DamageType.Physical, p, false, false);
        Check(g.Data.Kills > before, "enemies killed & counted");

        // death
        p.TakeDamage(999999f, DamageType.Physical, lv.Depth);
        Check(p.Dead, "player can die");

        // save / load roundtrip including vitals
        g.Data.Hp = 17f;
        g.Data.Mp = 5f;
        g.Save();
        var loaded = g.Load();
        Check(loaded != null && Mathf.Abs(loaded.Hp - 17f) < 0.01f && Mathf.Abs(loaded.Mp - 5f) < 0.01f, "save roundtrip vitals");
        Check(loaded.Inventory != null && loaded.Equipment != null && loaded.Skills != null, "save containers non-null");

        // sanitize removes unknown base ids
        loaded.Inventory.Add(new ItemInstance { BaseId = "does_not_exist", Rarity = "normal", Name = "bad", Ilvl = 1, ReqLevel = 1 });
        var beforeCount = loaded.Inventory.Count;
        var sanitize = typeof(Game).GetMethod("Sanitize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        sanitize?.Invoke(null, new object[] { loaded });
        Check(loaded.Inventory.Count == beforeCount - 1, "sanitize drops unknown base");

        // version migration (v1 -> v2) repairs old saves instead of crashing
        var oldSave = new SaveData { Version = 1, Hp = 0f, Embers = -5, Inventory = null, Equipment = null, Skills = null };
        var migrate = typeof(Game).GetMethod("Migrate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        migrate?.Invoke(null, new object[] { oldSave });
        sanitize?.Invoke(null, new object[] { oldSave });
        Check(oldSave.Version == Game.SaveVersion && oldSave.Hp < 0f && oldSave.Embers == 0 && oldSave.Inventory != null && oldSave.Equipment != null && oldSave.Skills != null, "save migration v1 -> v2");

        // sanitize drops unknown affix rolls / removed stat keys on items
        var badItem = ItemGenerator.Create("sword_short", 5, ItemRarity.Magic, new Rng(9));
        badItem.Affixes.Add(new AffixRoll { Id = "removed_affix", Value = 99 });
        badItem.Mods["unknownStat"] = 5f;
        var badSave = new SaveData();
        badSave.Inventory.Add(badItem);
        sanitize?.Invoke(null, new object[] { badSave });
        Check(badSave.Inventory.Count == 1 && badSave.Inventory[0].Affixes.TrueForAll(a => a.Id != "removed_affix") && !badSave.Inventory[0].Mods.ContainsKey("unknownStat"), "sanitize drops unknown affix/stat keys");

        // deeper boss variants (D2-inspired content expansion)
        Check(DungeonGenerator.PickBoss(3) == "warden" && DungeonGenerator.PickBoss(6) == "butcher" && DungeonGenerator.PickBoss(9) == "overlord" && DungeonGenerator.PickBoss(15) == "warden", "boss selection by depth");
        Check(DataRegistry.Monsters.ContainsKey("butcher") && DataRegistry.Monsters.ContainsKey("overlord"), "boss defs loaded");
        var m6 = DungeonGenerator.Generate(4242, 6);
        Check(m6.Spawns.Exists(sp => sp.MonsterId == "butcher"), "depth 6 spawns butcher");
        var m9 = DungeonGenerator.Generate(4242, 9);
        Check(m9.Spawns.Exists(sp => sp.MonsterId == "overlord"), "depth 9 spawns overlord");

        // item generation across all rarities for many ilvls
        var rng = new Rng(1234);
        for (int il = 1; il <= 30; il++)
            for (int k = 0; k < 20; k++)
                ItemGenerator.RandomDrop(il, rng, 50f, k % 5 == 0);
        Check(true, "item generation fuzz (600 rolls)");

        // ---- Diablo 2 inspired combat formulas ----
        Check(Mathf.Abs(Combat.HitChance(100f, 100f, 5, 5) - 0.5f) < 0.001f, "D2 hit chance formula");
        var res = new float[Combat.TypeCount];
        res[(int)DamageType.Fire] = 50f;
        Check(Mathf.Abs(Combat.MitigateDamage(100f, DamageType.Fire, res) - 50f) < 0.01f, "D2 fire resist 50% halves damage");
        res[(int)DamageType.Physical] = 80f;
        Check(Mathf.Abs(Combat.MitigateDamage(100f, DamageType.Physical, res, 0f, true) - 50f) < 0.01f, "D2 player physical DR caps at 50%");
        var immune = new float[Combat.TypeCount];
        immune[(int)DamageType.Cold] = 100f;
        Check(Combat.MitigateDamage(100f, DamageType.Cold, immune) == 0f, "D2 immune monster takes 0 damage");
        float broke = Combat.MitigateDamage(100f, DamageType.Cold, immune, 50f);
        Check(broke > 0f && broke <= 10f, "D2 1/5 immunity break with penetration");

        // ---- crafting / Horadric Cube style recipes ----
        var cd = g.Data;
        cd.Gold = 5000;
        cd.Embers = 200;
        cd.Inventory.Clear();
        var crng = new Rng(77);
        cd.Inventory.Add(ItemGenerator.Create("sword_short", 6, ItemRarity.Normal, crng));
        int embBefore = cd.Embers;
        Check(Crafting.Apply(CraftAction.Salvage, 0, crng, out _) && cd.Embers > embBefore, "craft: salvage gives embers");
        cd.Inventory.Clear();
        cd.Inventory.Add(ItemGenerator.Create("sword_short", 6, ItemRarity.Normal, crng));
        Check(Crafting.Apply(CraftAction.Upgrade, 0, crng, out _) && cd.Inventory[0].RarityEnum == ItemRarity.Magic, "craft: upgrade normal -> magic");
        Check(Crafting.Apply(CraftAction.Reroll, 0, crng, out _) && cd.Inventory[0].RarityEnum == ItemRarity.Magic && cd.Inventory[0].BaseId == "sword_short", "craft: reroll keeps base & rarity");
        cd.Inventory.Add(ItemGenerator.Create("sword_short", 6, ItemRarity.Rare, crng));
        int fi = cd.Inventory.Count - 1;
        Check(Crafting.Apply(CraftAction.ForgeUnique, fi, crng, out _) && cd.Inventory[fi].RarityEnum == ItemRarity.Unique, "craft: forge unique from base");
        cd.Inventory.Clear();
        for (int k = 0; k < 3; k++) cd.Inventory.Add(ItemGenerator.Create("ring_bronze", 6, ItemRarity.Rare, crng));
        var rec1 = DataRegistry.Crafting.CubeRecipes.Find(r => r.Id == "rare_rings_to_unique");
        Check(rec1 != null && Crafting.ApplyCube(rec1, crng, out _) && cd.Inventory.Count == 1 && cd.Inventory[0].Slot == "ring" && cd.Inventory[0].RarityEnum == ItemRarity.Unique, "cube: 3 rare rings -> unique ring");
        cd.Inventory.Clear();
        for (int k = 0; k < 3; k++) cd.Inventory.Add(ItemGenerator.Create("sword_short", 6, ItemRarity.Magic, crng));
        var rec2 = DataRegistry.Crafting.CubeRecipes.Find(r => r.Id == "magic3_to_rare");
        Check(rec2 != null && Crafting.ApplyCube(rec2, crng, out _) && cd.Inventory.Count == 1 && cd.Inventory[0].RarityEnum == ItemRarity.Rare && cd.Inventory[0].BaseId == "sword_short", "cube: 3 same-base magic -> rare");
        // equipment comparison simulation
        var cmp = g.Data.ComputeStatsWith(ItemGenerator.Create("axe_battle", 8, ItemRarity.Rare, crng));
        Check(cmp.WeaponAps > 0f && g.Data.ComputeStatsWith(null) != null, "comparison stats simulation");
        // attribute / skill point reset (respec)
        var rs = SaveData.CreateNew();
        rs.StatPoints = 5; rs.Strength += 3; rs.Vitality += 2; rs.StatPoints -= 5;
        int refundStats = rs.ResetAttributes();
        Check(refundStats == 5 && rs.StatPoints == 5 && rs.Strength == 10 && rs.Vitality == 10, "respec: attributes refunded");
        rs.Skills["cleave"] = 4; rs.Skills["fireball"] = 1; rs.Skills["whirlwind"] = 3;
        int refundSkills = rs.ResetSkills();
        Check(refundSkills == 5 && rs.SkillPoints == 5 && rs.SkillLevel("cleave") == 1 && rs.SkillLevel("whirlwind") == 1 && rs.SkillLevel("fireball") == 1, "respec: skills refunded (keeps unlock rank 1)");
        Check(SaveData.RespecCost(1) > 0, "respec cost defined");

        // visual equipment layers
        var sd = SaveData.CreateNew();
        sd.Equipment["weapon"] = ItemGenerator.Create("greatsword", 10, ItemRarity.Unique, crng);
        sd.Equipment["armor"] = ItemGenerator.Create("armor_plate", 10, ItemRarity.Rare, crng);
        sd.Equipment["offhand"] = ItemGenerator.Create("shield_iron", 7, ItemRarity.Magic, crng);
        sd.Equipment["helm"] = ItemGenerator.Create("helm_iron", 5, ItemRarity.Rare, crng);
        sd.Equipment["boots"] = ItemGenerator.Create("boots_leather", 5, ItemRarity.Normal, crng);
        var skin = HeroSprite.Get(sd);
        Check(skin != null && skin.GetWidth() == HeroSprite.Cell * HeroSprite.Cols && skin.GetHeight() == HeroSprite.Cell * HeroSprite.Rows, "hero sprite generated for equipment variants");

        // fresh floor, then exercise every skill
        g.EnterFloor(g.Data.Depth);
        var lv2 = g.Level;
        var p2 = lv2?.Player;
        Check(lv2 != null && p2 != null, "fresh floor after retry");
        if (p2 != null)
        {
            g.Data.SkillPoints = 4;
            int castCount = 0;
            foreach (var def in DataRegistry.Skills)
            {
                if (g.Data.SkillLevel(def.Id) <= 0) g.Data.Skills[def.Id] = 1;
                p2.Mp = p2.MaxMp;
                int idx = DataRegistry.Skills.IndexOf(def);
                p2.TryCastSkill(idx, p2.Position + Vector2.Right * 80f);
                castCount++;
            }
            Check(castCount == DataRegistry.Skills.Count, "all skills invoked");
        }

        // descend
        g.Descend();
        Check(g.Data.Depth == 2, "descend increments depth");

        GD.Print($"SMOKE RESULT pass={_smokePass} fail={_smokeFail}");
        // Defer the quit so queued frees / resources settle before exit.
        _quitAt = _t + 0.2f;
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
        data.Skills["froststep"] = 1;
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
                else if (DataRegistry.Skills.Count > 3 && d > 70f && d < 130f && p.SkillCooldown(3) <= 0 && p.Mp >= DataRegistry.Skills[3].MpCost) p.TryCastSkill(3, e.Position);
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
