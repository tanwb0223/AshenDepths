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
    private string _cliClass = "warrior";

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
            if (a == "--autostart" || a == "--bot" || a == "--continue" || a == "--give" || a == "--smoke" || a == "--rush") return true;
            if (a.StartsWith("--shots=") || a.StartsWith("--shotdir=") || a.StartsWith("--ui=") || a.StartsWith("--quit=") ||
                a.StartsWith("--depth=") || a.StartsWith("--hover=") || a.StartsWith("--cast=") ||
                a.StartsWith("--kill=") || a.StartsWith("--tp=") || a.StartsWith("--dieat=") ||
                a.StartsWith("--saveat=") || a.StartsWith("--descendat=") || a.StartsWith("--mouse=") ||
                a.StartsWith("--click=") || a.StartsWith("--drag=") || a.StartsWith("--key=") ||
                a.StartsWith("--class=")) return true;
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
            if (a.StartsWith("--class=")) _cliClass = a.Substring(8);
            if (a == "--continue") _events.Add((_startAt, "continue"));
            if (a == "--rush") _events.Add((_startAt, "rush"));
            if (a.StartsWith("--rushkill=") && float.TryParse(a.Substring(11), NumberStyles.Float, CultureInfo.InvariantCulture, out float rkt)) _events.Add((rkt, "rushkill"));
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
            Game.I.StartNewGame(_cliClass);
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
            Key key = ParseDevKey(name);
            if (key != Key.None)
            {
                SendKey(key, true);
                AddEvent(_t + 0.05f, "keyup:" + name);
            }
        }
        else if (what.StartsWith("keyup:"))
        {
            string name = what.Substring(6).ToLowerInvariant();
            Key key = ParseDevKey(name);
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
            else if (panel == "gem") ui.Gem.Visible = true;
            else if (panel == "class") ui.Menu.OpenClassSelect();
            else if (panel == "quest") ui.QuestLog.Visible = true;
            else if (panel == "ending") ui.ShowEnding();
            else if (panel == "achievement") ui.OpenAchievement();
            else if (panel == "codex") ui.OpenCodex(null);
            else if (panel == "drops") ui.OpenCodex("drop");
            else if (panel == "difficulty") ui.OpenDifficulty(false);
            else if (panel == "shop") ui.OpenShop("pip");
            else if (panel == "dialogue" && Game.I.Level != null && Game.I.Level.Npcs.Count > 0) ui.OpenDialogue(Game.I.Level.Npcs[0]);
            else if (panel == "dialogue2" && Game.I.Level != null && Game.I.Level.Npcs.Count > 1) ui.OpenDialogue(Game.I.Level.Npcs[1]);
            else if (panel == "settings") ui.OpenSettings();
            else if (panel == "hotkeys") ui.OpenHotkeys();
            else if (panel == "roles") ui.Menu?.OpenSlotSelect();
            else if (panel == "relic" && Game.I.Data != null)
            {
                var rc = Relics.PickChoices(Game.I.Data, 3, 7);
                ui.OpenRelicChoice(rc, null);
            }
            else if (panel == "world") ui.WorldMap.Open();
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
        else if (what == "dlg") // dev: open dialogue with first npc
        {
            var lv = Game.I.Level;
            if (lv != null && lv.Npcs.Count > 0) Game.I.Ui.OpenDialogue(lv.Npcs[0]);
        }
        else if (what.StartsWith("opt:")) // dev: choose dialogue option index
        {
            int oi = int.TryParse(what.Substring(4), out int v) ? v : 0;
            Game.I.Ui.Dialogue.DebugChoose(oi);
        }
        else if (what.StartsWith("adv:")) // dev: advance dialogue n times
        {
            int n = int.TryParse(what.Substring(4), out int v) ? v : 1;
            for (int i = 0; i < n; i++) Game.I.Ui.Dialogue.DebugAdvance();
        }
        else if (what == "rush")
        {
            Game.I.StartBossRush();
        }
        else if (what == "rushkill")
        {
            var lv = Game.I.Level;
            if (lv != null && lv.Boss != null && IsInstanceValid(lv.Boss) && !lv.Boss.Dead)
                lv.Boss.TakeDamage(9999999f, DamageType.Physical, lv.Player, false, false);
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
                else if (which == "shrine" && level.Shrine != null && IsInstanceValid(level.Shrine))
                    level.Player.Position = level.Shrine.Position + new Vector2(0, 40);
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

    private static Key ParseDevKey(string name)
    {
        if (name == "esc" || name == "escape") return Key.Escape;
        if (name == "space") return Key.Space;
        if (name.Length == 2 && name[0] == 'k' && char.IsDigit(name[1])) return DataRegistry.KeyFromString(name.Substring(1));
        if (name.Length == 2 && name[0] == 'f' && int.TryParse(name.Substring(1), out int fn) && fn >= 1 && fn <= 8)
            return DataRegistry.KeyFromString("F" + fn);
        return Key.None;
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
        var sanitize = typeof(Game).GetMethod("Sanitize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var migrate = typeof(Game).GetMethod("Migrate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        // ---- class / skill-tree data integrity (3 classes x 3 trees x 10 skills = 90) ----
        Check(DataRegistry.Classes.Count == 3 && DataRegistry.Skills.Count == 90, "3 classes / 90 skills loaded");
        bool treesOk = true, refsOk = true, keysOk = true, kindsOk = true;
        foreach (var cls in DataRegistry.Classes)
        {
            if (cls.Trees == null || cls.Trees.Count != 3) treesOk = false;
            var cskills = DataRegistry.ClassSkills(cls.Id);
            if (cskills.Count != 30) treesOk = false;
            foreach (var tr in cls.Trees ?? new System.Collections.Generic.List<ClassTreeDef>())
                if (DataRegistry.TreeSkills(cls.Id, tr.Id).Count != 10) treesOk = false;
            var keySet = new HashSet<string>();
            int activeCount = 0;
            foreach (var def in cskills)
            {
                if (def.MaxRank != 20) kindsOk = false;
                if (def.Kind != "active" && def.Kind != "passive" && def.Kind != "aura" && def.Kind != "summon") kindsOk = false;
                if (def.Prereq != null)
                    foreach (var pr in def.Prereq)
                        if (!DataRegistry.SkillMap.ContainsKey(pr) || DataRegistry.SkillMap[pr].ClassId != cls.Id) refsOk = false;
                if (def.Synergies != null)
                    foreach (var sy in def.Synergies)
                        if (!DataRegistry.SkillMap.ContainsKey(sy.Skill) || DataRegistry.SkillMap[sy.Skill].ClassId != cls.Id) refsOk = false;
                if (def.Kind == "passive" && (def.Passive == null && (def.PassiveWeapon == null || def.PassiveWeapon.Count == 0))) kindsOk = false;
                if (def.Kind == "active" || def.Kind == "summon")
                {
                    activeCount++;
                    if (string.IsNullOrEmpty(def.Key) || !keySet.Add(def.Key)) keysOk = false;
                }
            }
            if (activeCount > 10) keysOk = false;
            if (DataRegistry.ActiveSkills(cls.Id).Count != activeCount) keysOk = false;
            if (DataRegistry.ActiveIndexForKey(cls.Id, "1") < 0) keysOk = false;
        }
        Check(treesOk, "class trees: 3 classes x 3 trees x 10 skills");
        Check(refsOk, "all prereq/synergy ids valid and same class");
        Check(keysOk, "active hotkeys mapped per class (<=10)");
        Check(kindsOk, "maxRank=20 and passive/aura data valid");

        // every skill has its own runtime-generated 48x48 icon (2x logical 24px grid)
        int iconOk = 0;
        var iconImages = new HashSet<string>();
        foreach (var def in DataRegistry.Skills)
        {
            var tex = SkillIcons.Get(def);
            if (tex == null || tex.GetWidth() != 48 || tex.GetHeight() != 48) continue;
            iconOk++;
            var dataBytes = tex.GetImage().GetData();
            iconImages.Add(System.Convert.ToBase64String(dataBytes));
        }
        Check(iconOk == 90 && iconImages.Count == 90, "90 distinct skill icons generated");

        // class-specific hero appearance (same default gear, different class)
        var cw = HeroSprite.Get(SaveData.CreateNew("warrior"));
        var cm = HeroSprite.Get(SaveData.CreateNew("mage"));
        var ch = HeroSprite.Get(SaveData.CreateNew("hunter"));
        var bw = System.Convert.ToBase64String(cw.GetImage().GetData());
        var bm = System.Convert.ToBase64String(cm.GetImage().GetData());
        var bh = System.Convert.ToBase64String(ch.GetImage().GetData());
        Check(cw.GetWidth() == HeroSprite.TexCell * HeroSprite.Cols && bw != bm && bw != bh && bm != bh, "class hero appearances differ");

        // class-themed unique weapons
        Check(DataRegistry.Uniques.Count >= 15 && ItemGenerator.UniquesForBase("long_bow").Count > 0
              && ItemGenerator.UniquesForBase("war_spear").Count > 0 && ItemGenerator.UniquesForBase("apprentice_wand").Count > 0,
            "class unique weapons configured");
        var longBowUnique = ItemGenerator.CraftUniqueForBase("long_bow", 10, new Rng(5));
        Check(longBowUnique != null && longBowUnique.RarityEnum == ItemRarity.Unique && longBowUnique.BaseId == "long_bow" && longBowUnique.Mods.Count > 0,
            "craft unique weapon from long_bow");

        // ---- stage: unique specials, class sets, sockets & gems, deeper monsters ----
        Check(DataRegistry.GemList.Count == 13 && DataRegistry.Sets.Count == 4 && DataRegistry.Uniques.Count >= 24, "gems / runes / sets / uniques data loaded");
        var abyssSet = DataRegistry.SetFor("abysswalker");
        Check(abyssSet != null && abyssSet.Pieces.Count == 3 && abyssSet.Bonuses.Count == 2
              && abyssSet.Pieces.TrueForAll(id => DataRegistry.UniqueMap.ContainsKey(id))
              && abyssSet.Bonuses[1].Specials.Exists(sp => sp.Effect == "nova" && sp.Trigger == "onkill" && sp.DamageType == "lightning"),
            "4th class-neutral set 深渊行者 configured (2/3-piece bonuses + onkill nova)");
        int uniqueWithSpecials = 0;
        foreach (var u in DataRegistry.Uniques) if (u.Specials != null && u.Specials.Count > 0) uniqueWithSpecials++;
        Check(uniqueWithSpecials >= 15, "unique items carry special effects");

        // set bonuses + class restriction
        var setD = SaveData.CreateNew("warrior");
        setD.Level = 14;
        var setRng = new Rng(31);
        var warBladeDef = DataRegistry.UniqueMap["set_war_blade"];
        var warBlade = ItemGenerator.MakeUnique(warBladeDef, setRng);
        setD.Equipment["weapon"] = warBlade;
        setD.Equipment["armor"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["set_war_plate"], setRng);
        var set2 = setD.ComputeStats();
        Check(set2.DamagePct >= 27f - 0.01f, "set 2-piece bonus applied");
        setD.Equipment["helm"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["set_war_helm"], setRng);
        var set3 = setD.ComputeStats();
        Check(set3.AttackSpeed >= 12f - 0.01f && set3.Specials.Exists(sp => sp != null && sp.Effect == "nova" && sp.Trigger == "onhit"),
            "set 3-piece bonus mods + proc special");
        var hunterD = SaveData.CreateNew("hunter");
        hunterD.Level = 14;
        Check(!hunterD.CanEquip(warBlade) && (hunterD.EquipBlockReason(warBlade) ?? "").Contains("职业限定"), "class-restricted set piece blocked for other class");
        Check(setD.CanEquip(warBlade), "set piece allowed for matching class");
        Check(ItemGenerator.UniquesForBase("sword_long", -1, "hunter").Count == 0, "class-specific uniques filtered from wrong class");
        var windDef = DataRegistry.UniqueMap["windwhisper"];
        var wind = ItemGenerator.MakeUnique(windDef, setRng);
        Check(wind.Specials.Exists(sp => sp.Effect == "extra_projectile" && sp.Value >= 1f), "unique bow has extra projectile special");
        var procD = SaveData.CreateNew("warrior");
        procD.Equipment["ring1"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["ember_ring"], setRng);
        var procStats = procD.ComputeStats();
        Check(procStats.Specials.Exists(sp => sp.Effect == "nova" && sp.Trigger == "onhit"), "equipped unique compiles proc special");

        // sockets + gems: add sockets, socket gems, stats include gem mods, clear sockets
        var sockD = g.Data;
        sockD.Inventory.Clear();
        sockD.Gold = 5000;
        sockD.Embers = 500;
        sockD.Inventory.Clear();
        sockD.Inventory.Add(ItemGenerator.Create("sword_short", 5, ItemRarity.Rare, new Rng(13)));
        bool add3 = Crafting.AddSocket(0, out _) && Crafting.AddSocket(0, out _) && Crafting.AddSocket(0, out _);
        Check(add3 && sockD.Inventory[0].SocketCount == 3 && Crafting.CannotAddSocket(sockD.Inventory[0], sockD) != null, "socket count capped by rarity (rare=3)");
        sockD.Gems["ruby"] = 2;
        sockD.Gems["rune_el"] = 1;
        var beforeGemStats = sockD.ComputeStatsWith(sockD.Inventory[0]);
        Check(Crafting.SocketGem(0, "ruby", out _) && Crafting.SocketGem(0, "ruby", out _) && Crafting.SocketGem(0, "rune_el", out _)
              && sockD.Inventory[0].Socketed.Count == 3 && !sockD.Gems.ContainsKey("ruby") && !sockD.Gems.ContainsKey("rune_el"),
            "socket gems consume materials and fill sockets");
        var afterGemStats = sockD.ComputeStatsWith(sockD.Inventory[0]);
        Check(Mathf.Abs((afterGemStats.MaxHp - beforeGemStats.MaxHp) - 40f) < 0.01f && Mathf.Abs((afterGemStats.DamageFlat - beforeGemStats.DamageFlat) - 2f) < 0.01f,
            "socketed gem mods applied to stats");
        Check(!Crafting.SocketGem(0, "ruby", out _), "socketing fails when no gems / full sockets");
        Check(!string.IsNullOrEmpty(ItemGenerator.SpecialDesc(DataRegistry.UniqueMap["ember_ring"].Specials[0])), "special desc helper");
        int goldBeforeClear = sockD.Gold;
        Check(Crafting.ClearSockets(0, out _) && sockD.Inventory[0].Socketed.Count == 0 && sockD.Gems["ruby"] == 2 && sockD.Gems["rune_el"] == 1 && sockD.Gold < goldBeforeClear,
            "clear sockets returns gems for gold");
        sockD.Gems.Remove("rune_tir"); sockD.Gems.Remove("rune_sol");
        sockD.Gems["rune_el"] = 4;
        Check(Crafting.UpgradeRune("rune_el", out _) && sockD.Gems["rune_el"] == 1
              && sockD.Gems.TryGetValue("rune_tir", out int tirCount) && tirCount == 1,
            "rune upgrade: 3 el -> 1 tir");
        Check(!Crafting.UpgradeRune("rune_el", out _), "rune upgrade requires 3 copies");
        sockD.Gems["rune_ral"] = 3;
        Check(!Crafting.UpgradeRune("rune_ral", out _), "ral is top-tier rune (no further upgrade)");
        // charm slot: new base, rolls affixes, equips into charm slot, contributes stats
        Check(DataRegistry.Bases.ContainsKey("charm_bone") && DataRegistry.Bases["charm_bone"].Slot == "charm"
              && SaveData.EquipSlots.Length == 11 && SaveData.SlotNames.ContainsKey("charm"), "charm base & equip slot configured");
        var charmD = SaveData.CreateNew("warrior");
        charmD.Level = 30;
        var charmItem = ItemGenerator.RandomCharm(12, new Rng(31), rare: true);
        Check(charmItem != null && charmItem.Slot == "charm" && charmItem.RarityEnum == ItemRarity.Rare && charmItem.Affixes.Count >= 2,
            "random charm rolls rare affixes");
        charmD.Inventory.Add(charmItem);
        var charmStatsBefore = charmD.ComputeStats();
        bool charmEquipped = charmD.EquipFromInventory(charmItem);
        var charmStatsAfter = charmD.ComputeStats();
        bool charmChanged = false;
        foreach (var kv in charmItem.Mods) if (Mathf.Abs(kv.Value) > 0.001f) { charmChanged = true; break; }
        bool statsDiff = charmStatsAfter.Strength != charmStatsBefore.Strength || charmStatsAfter.Dexterity != charmStatsBefore.Dexterity
            || charmStatsAfter.Vitality != charmStatsBefore.Vitality || charmStatsAfter.Energy != charmStatsBefore.Energy
            || charmStatsAfter.MaxHp != charmStatsBefore.MaxHp || charmStatsAfter.MaxMp != charmStatsBefore.MaxMp
            || charmStatsAfter.DamageFlat != charmStatsBefore.DamageFlat || charmStatsAfter.SpellPower != charmStatsBefore.SpellPower
            || charmStatsAfter.Armor != charmStatsBefore.Armor || charmStatsAfter.AttackRating != charmStatsBefore.AttackRating
            || charmStatsAfter.CritChance != charmStatsBefore.CritChance || charmStatsAfter.CritDamage != charmStatsBefore.CritDamage
            || charmStatsAfter.LifeLeech != charmStatsBefore.LifeLeech || charmStatsAfter.ResFire != charmStatsBefore.ResFire
            || charmStatsAfter.ResCold != charmStatsBefore.ResCold || charmStatsAfter.ResLightning != charmStatsBefore.ResLightning
            || charmStatsAfter.ResPoison != charmStatsBefore.ResPoison || charmStatsAfter.ResMagic != charmStatsBefore.ResMagic
            || charmStatsAfter.MagicFind != charmStatsBefore.MagicFind || charmStatsAfter.GoldFind != charmStatsBefore.GoldFind
            || charmStatsAfter.HpRegen != charmStatsBefore.HpRegen || charmStatsAfter.MpRegen != charmStatsBefore.MpRegen
            || charmStatsAfter.FireDmgPct != charmStatsBefore.FireDmgPct || charmStatsAfter.ColdDmgPct != charmStatsBefore.ColdDmgPct
            || charmStatsAfter.LightningDmgPct != charmStatsBefore.LightningDmgPct || charmStatsAfter.PoisonDmgPct != charmStatsBefore.PoisonDmgPct
            || charmStatsAfter.PierceChance != charmStatsBefore.PierceChance || charmStatsAfter.DodgeChance != charmStatsBefore.DodgeChance
            || charmStatsAfter.StunChance != charmStatsBefore.StunChance || charmStatsAfter.ManaAbsorbPct != charmStatsBefore.ManaAbsorbPct
            || charmStatsAfter.PhysicalRes != charmStatsBefore.PhysicalRes;
        Check(charmEquipped && charmD.Equipment.TryGetValue("charm", out var charmEq) && charmEq == charmItem && charmChanged && statsDiff,
            "charm equips into dedicated slot and applies its mods");

        // high-tier gems: data, socketing, drop pool
        Check(DataRegistry.GemMap.ContainsKey("diamond") && DataRegistry.GemMap.ContainsKey("onyx") && DataRegistry.GemMap.ContainsKey("amethyst"),
            "3 high-tier gems loaded (diamond/onyx/amethyst)");
        var gemTestD = g.Data;
        gemTestD.Inventory.Clear();
        gemTestD.Gold = 9999; gemTestD.Embers = 999;
        gemTestD.Inventory.Add(ItemGenerator.Create("sword_short", 5, ItemRarity.Rare, new Rng(41)));
        Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _);
        gemTestD.Gems["diamond"] = 1; gemTestD.Gems["onyx"] = 1; gemTestD.Gems["amethyst"] = 1;
        var gemBefore = gemTestD.ComputeStatsWith(gemTestD.Inventory[0]);
        bool gs1 = Crafting.SocketGem(0, "diamond", out _);
        bool gs2 = Crafting.SocketGem(0, "onyx", out _);
        bool gs3 = Crafting.SocketGem(0, "amethyst", out _);
        Check(gs1 && gs2 && gs3 && gemTestD.Inventory[0].Socketed.Count == 3, "high-tier gems socket into equipment");
        var gemAfter = gemTestD.ComputeStatsWith(gemTestD.Inventory[0]);
        Check(gemAfter.ResFire >= gemBefore.ResFire + 7.9f && gemAfter.Armor >= gemBefore.Armor + 24.9f
              && gemAfter.SpellPower >= gemBefore.SpellPower + 9.9f && gemAfter.Penetration >= gemBefore.Penetration + 5.9f,
            "high-tier gem mods applied to stats");
        gemTestD.Inventory.Clear();

        // relic codex tab
        var rcx = SaveData.CreateNew("warrior");
        Story.Override = rcx;
        rcx.SeenRelics.Clear();
        Check(Codex.RelicProgress().total == 12 && Codex.RelicProgress().seen == 0, "relic codex starts empty with 12 entries");
        Check(Relics.Grant(rcx, "flame_heart") && Codex.IsRelicSeen("flame_heart") && Codex.RelicProgress().seen == 1,
            "granting a relic unlocks it in the relic codex");
        ui.OpenCodex("relic");
        Check(ui.Codex.Visible && ui.Codex.CurrentTab == "relic", "codex relic tab opens");
        ui.CloseAllPanels();
        Story.Override = null;

        // appearance (幻化): unlock rules, cache key changes sprite, sanitize cleans
        Check(HeroSprite.Appearances.Length == 8, "8 appearance themes configured");
        var appD = SaveData.CreateNew("warrior");
        HeroSprite.RefreshAppearances(appD);
        Check(appD.UnlockedAppearances.Count == 0, "fresh character has no unlocked appearance themes");
        appD.MaxDepth = 5;
        HeroSprite.RefreshAppearances(appD);
        Check(appD.UnlockedAppearances.Contains("ember"), "depth 5 unlocks 余烬行者 appearance");
        appD.Appearance = "ember";
        var sprDefault = HeroSprite.Get(SaveData.CreateNew("warrior"));
        var sprEmber = HeroSprite.Get(appD);
        Check(System.Convert.ToBase64String(sprDefault.GetImage().GetData()) != System.Convert.ToBase64String(sprEmber.GetImage().GetData()),
            "appearance theme changes generated hero sprite");
        // ring / amulet / charm rarity affects the sprite accent, so it must be in the cache key
        var appRingA = SaveData.CreateNew("warrior");
        appRingA.Equipment["ring1"] = ItemGenerator.Create("ring_bronze", 5, ItemRarity.Normal, new Rng(11));
        var appRingB = SaveData.CreateNew("warrior");
        appRingB.Equipment["ring1"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["ember_ring"], new Rng(11));
        var sprRingA = HeroSprite.Get(appRingA);
        var sprRingB = HeroSprite.Get(appRingB);
        Check(System.Convert.ToBase64String(sprRingA.GetImage().GetData()) != System.Convert.ToBase64String(sprRingB.GetImage().GetData()),
            "ring rarity change rebuilds the hero sprite (cache key includes all equip slots)");
        var appBad = SaveData.CreateNew("warrior");
        appBad.Appearance = "hacked"; appBad.UnlockedAppearances = new List<string> { "ember", "bad_app", "ember" };
        sanitize?.Invoke(null, new object[] { appBad });
        Check(appBad.Appearance == "" && appBad.UnlockedAppearances.Count == 1 && appBad.UnlockedAppearances[0] == "ember",
            "sanitize cleans unknown appearance ids");
        appBad.Appearance = "ember";
        appBad.UnlockedAppearances = new List<string> { "ember" };
        sanitize?.Invoke(null, new object[] { appBad });
        Check(appBad.Appearance == "ember", "sanitize keeps unlocked appearance selection");

        // prestige / paragon: unlock condition, paragon bonuses, reset preserves meta, sanitize
        var presD = SaveData.CreateNew("warrior");
        presD.Level = 20; presD.MaxDepth = 5; presD.Chapter = 3;
        Check(!presD.CanPrestige, "prestige locked before story clear or 20 floors");
        presD.Chapter = 6; presD.UnlockedEndless = true;
        Check(presD.CanPrestige && SaveData.PrestigeParagonGain(20, 20, 0) >= 3, "prestige unlocks after story clear and level 20");
        var baseStats = SaveData.CreateNew("warrior").ComputeStats();
        presD.ParagonPoints = 5;
        var parStats = presD.ComputeStats();
        Check(parStats.DamagePct >= baseStats.DamagePct + 9.9f && parStats.MaxHp >= baseStats.MaxHp * 1.099f
              && parStats.MagicFind >= baseStats.MagicFind + 9.9f, "paragon points grant +2% dmg/hp/mf each");
        var presBad = SaveData.CreateNew("warrior");
        presBad.Prestige = 500; presBad.ParagonPoints = 5000;
        sanitize?.Invoke(null, new object[] { presBad });
        Check(presBad.Prestige == 99 && presBad.ParagonPoints == 999, "sanitize clamps prestige/paragon");
        Check(DataRegistry.Achievements.Exists(a => a.Id == "ach_prestige_1") && DataRegistry.Achievements.Exists(a => a.Id == "ach_prestige_3"),
            "prestige achievements configured");

        // inventory paging: 3 pages x 40 = 120 slots; sanitize keeps up to 120
        Check(SaveData.InventorySize == 120 && SaveData.InventoryPages == 3 && SaveData.InventoryPageSize == 40,
            "inventory has 3 pages of 40 slots");
        var pageSave = SaveData.CreateNew("warrior");
        var pageRng = new Rng(77);
        for (int k = 0; k < 125; k++) pageSave.Inventory.Add(ItemGenerator.Create("sword_short", 3, ItemRarity.Normal, pageRng));
        sanitize?.Invoke(null, new object[] { pageSave });
        Check(pageSave.Inventory.Count == 120, "sanitize keeps up to 120 inventory items (3 pages)");

        // multi-character save slots
        int prevSlot = g.ActiveSlot;
        int slotLevelBefore = g.Data.Level;
        g.SelectSlot(2);
        g.Save();
        Check(g.SlotHasSave(2), "multi-character slot save creates slot file");
        g.Data.Level = 77;
        g.SelectSlot(0);
        var slot2Loaded = g.LoadSlot(2);
        Check(slot2Loaded != null && slot2Loaded.Level == slotLevelBefore, "multi-character slots store independent data");
        g.Data.Level = slotLevelBefore;
        g.SelectSlot(2);
        var activeSlotLoaded = g.Load();
        Check(activeSlotLoaded != null && activeSlotLoaded.Level == slotLevelBefore, "Load reads the active slot");
        g.SelectSlot(0);
        Check(g.DeleteSlot(2) && !g.SlotHasSave(2), "slot delete removes the save file");
        Check(g.ActiveSlot == prevSlot, "slot selection restored for remaining tests");

        // "新的旅程" never silently overwrites an existing character:
        // with a free slot it switches to the empty slot, only confirming when all 3 are occupied
        int savedSlot = g.ActiveSlot;
        bool savedSlotHasSave = g.SlotHasSave(savedSlot);
        int firstEmpty = g.FirstEmptySlot();
        Check(firstEmpty >= 0 && firstEmpty != savedSlot, "a free character slot exists for a new journey");
        if (savedSlotHasSave)
        {
            var savedSnap = g.LoadSlot(savedSlot);
            int beforeLevel = savedSnap.Level;
            int beforeGold = savedSnap.Gold;
            ui.Menu.OnNewGame();
            Check(ui.Menu.ClassSelecting && !ui.Menu.ConfirmingOverwrite && g.ActiveSlot == firstEmpty,
                "new journey switches to an empty slot instead of overwriting the save");
            // cancelling returns to the previous slot without writing anything
            ui.Menu.CancelClassSelect();
            Check(!ui.Menu.ClassSelecting && g.ActiveSlot == savedSlot, "cancelling class select restores the previous slot");
            ui.Menu.OnNewGame();
            g.Save(); // simulate the new character saving into the newly selected empty slot
            Check(g.SlotHasSave(firstEmpty) && g.LoadSlot(savedSlot) != null && g.LoadSlot(savedSlot).Level == beforeLevel
                  && g.LoadSlot(savedSlot).Gold == beforeGold,
                "new journey writes to the new slot and keeps the old save intact");
            Check(g.DeleteSlot(firstEmpty), "cleanup: new journey test slot removed");
        }
        g.SelectSlot(savedSlot);
        // all slots occupied -> explicit confirmation required, and cancelling keeps the save
        g.SelectSlot(0);
        if (!g.SlotHasSave(0)) g.Save();
        g.SelectSlot(1); g.Save(); g.SelectSlot(2); g.Save();
        g.SelectSlot(0);
        ui.Menu.OnNewGame();
        Check(ui.Menu.ConfirmingOverwrite && !ui.Menu.ClassSelecting, "new journey asks for confirmation when all slots are occupied");
        ui.Menu.CancelClassSelect();
        Check(g.SlotHasSave(0) && g.SlotHasSave(1) && g.SlotHasSave(2), "cancelling the overwrite confirmation keeps every save");
        g.SelectSlot(1); Check(g.DeleteSlot(1), "cleanup: test slot 1 removed");
        g.SelectSlot(2); Check(g.DeleteSlot(2), "cleanup: test slot 2 removed");
        g.SelectSlot(savedSlot);

        // ---- character-select cards: browsing a card must NOT switch the active slot ----
        // Clicking a card used to call SelectSlot immediately, so Esc left ActiveSlot pointing
        // at the viewed slot while Game.I.Data still held the previous character's progress.
        var menuSlot = ui.Menu;
        int originSlot = g.ActiveSlot;
        int otherSlot = (originSlot + 1) % Game.SlotCount;
        menuSlot.OpenSlotSelect();
        menuSlot.DebugSelectSlotCard(otherSlot);
        Check(menuSlot.SlotSelecting && menuSlot.SlotSelected == otherSlot && g.ActiveSlot == originSlot
              && GameSettings.LastSlot == originSlot,
            "clicking a character card selects it without switching the active slot");
        menuSlot.DebugCloseSlotSelect();
        Check(!menuSlot.SlotSelecting && g.ActiveSlot == originSlot,
            "Esc / 返回 from the character-select panel keeps the previous active slot");
        // committing via 继续角色 / 新的角色 does switch the slot
        menuSlot.OpenSlotSelect();
        menuSlot.DebugSelectSlotCard(otherSlot);
        if (g.SlotHasSave(otherSlot))
        {
            int targetLevel = g.LoadSlot(otherSlot).Level;
            menuSlot.DebugPressSlotPlay();
            Check(g.ActiveSlot == otherSlot && g.Data.Level == targetLevel,
                "继续角色 commits the slot switch and loads that slot's save");
        }
        else
        {
            menuSlot.DebugPressSlotPlay();
            Check(g.ActiveSlot == otherSlot && menuSlot.ClassSelecting,
                "新的角色 commits the slot switch before class selection");
            menuSlot.CancelClassSelect();
            Check(g.ActiveSlot == originSlot,
                "cancelling 新的角色 restores the original active slot");
        }
        g.SelectSlot(originSlot);
        ui.CloseAllPanels();

        // skill hotkey bindings: custom key routes to the skill, conflicts swap, validation + persistence
        GameSettings.ResetSkillKeys(false);
        var wActives = DataRegistry.ActiveSkills("warrior");
        var firstSkill = wActives[0];
        Check(GameSettings.SkillKey(firstSkill) == GameSettings.DefaultSkillKey(firstSkill) && GameSettings.IsBindableKey("F1"),
            "default skill hotkeys come from data and F1-F8 are bindable");
        GameSettings.BindSkillKey("warrior", firstSkill.Id, "F1", false);
        Check(GameSettings.SkillKey(firstSkill) == "F1" && DataRegistry.ActiveIndexForKey("warrior", "F1") == DataRegistry.SkillIndexMap[firstSkill.Id],
            "custom hotkey routes to the bound skill");
        var secondSkill = wActives[1];
        string secondOld = GameSettings.SkillKey(secondSkill);
        GameSettings.BindSkillKey("warrior", secondSkill.Id, "F1", false);
        Check(GameSettings.SkillKey(secondSkill) == "F1" && GameSettings.SkillKey(firstSkill) == secondOld,
            "binding a conflicting key swaps the two skills");
        GameSettings.ResetSkillKeys(false);
        GameSettings.SkillKeys["bad_skill_id"] = "F1";
        GameSettings.SkillKeys[firstSkill.Id] = "Bogus";
        GameSettings.ValidateSkillKeys();
        Check(!GameSettings.SkillKeys.ContainsKey("bad_skill_id") && !GameSettings.SkillKeys.ContainsKey(firstSkill.Id),
            "invalid skill hotkey bindings are dropped");
        GameSettings.BindSkillKey("warrior", firstSkill.Id, "F2", false);
        var hkPanel = ui.Hotkeys;
        ui.OpenHotkeys();
        Check(hkPanel.Visible && ui.IsModalOpen && hkPanel.ClassIndex >= 0, "hotkey panel opens (modal)");
        hkPanel.SelectClassTab(1);
        Check(hkPanel.ClassIndex == 1, "hotkey panel switches class tab");
        hkPanel.Close();
        Check(!hkPanel.Visible, "hotkey panel closes");
        GameSettings.ResetSkillKeys(false);
        g.SelectSlot(savedSlot);

        // sanitize sockets / gems
        var gBadSave = SaveData.CreateNew("warrior");
        var gsItem = ItemGenerator.Create("armor_leather", 5, ItemRarity.Magic, new Rng(17));
        gsItem.SocketCount = 99;
        gsItem.Socketed.Add("ruby");
        gsItem.Socketed.Add("unknown_gem");
        gBadSave.Inventory.Add(gsItem);
        gBadSave.Gems["ruby"] = 2;
        gBadSave.Gems["bad_gem"] = 5;
        sanitize?.Invoke(null, new object[] { gBadSave });
        Check(gBadSave.Inventory[0].SocketCount <= 2 && gBadSave.Inventory[0].Socketed.Count == 1 && gBadSave.Inventory[0].Socketed[0] == "ruby"
              && !gBadSave.Gems.ContainsKey("bad_gem") && gBadSave.Gems["ruby"] == 2,
            "sanitize clamps sockets & drops unknown gems");
        var stackSave = SaveData.CreateNew("warrior");
        stackSave.Potions = 42;
        sanitize?.Invoke(null, new object[] { stackSave });
        Check(stackSave.Potions == 42, "potions stack beyond 9 (up to MaxPotions)");
        stackSave.Potions = 500;
        sanitize?.Invoke(null, new object[] { stackSave });
        Check(stackSave.Potions == SaveData.MaxPotions, "potion stack clamped at MaxPotions");

        // ---- story system (v5) assertions ----
        Check(DataRegistry.StoryData.Chapters.Count == 6 && DataRegistry.StoryData.Npcs.Count == 6
              && DataRegistry.StoryData.Quests.Count >= 22 && DataRegistry.StoryData.Dialogues.Count >= 100,
            "story.json: 6 chapters, 6 npcs, 23 quests, 116 dialogue nodes");
        bool storyRefs = true;
        foreach (var q in DataRegistry.StoryData.Quests)
        {
            if (DataRegistry.Npc(q.Giver) == null || DataRegistry.Npc(q.Turnin) == null) storyRefs = false;
            foreach (var r in q.Requires ?? new System.Collections.Generic.List<string>())
                if (DataRegistry.Quest(r) == null) storyRefs = false;
            foreach (var u in q.Rewards?.Uniques ?? new System.Collections.Generic.List<string>())
                if (!DataRegistry.UniqueMap.ContainsKey(u)) storyRefs = false;
        }
        foreach (var n in DataRegistry.StoryData.Npcs)
        {
            if (NpcSprite.Get(n) == null) storyRefs = false;
            if (n.Greeting == null || n.Greeting.Count == 0) storyRefs = false;
            foreach (var gg in n.Greeting)
                if (DataRegistry.Dialogue(gg.Node) == null) storyRefs = false;
        }
        foreach (var kv in DataRegistry.StoryData.Dialogues)
        {
            var nd = kv.Value;
            if (!string.IsNullOrEmpty(nd.Next) && DataRegistry.Dialogue(nd.Next) == null) storyRefs = false;
            if (!string.IsNullOrEmpty(nd.Speaker) && DataRegistry.Npc(nd.Speaker) == null) storyRefs = false;
            foreach (var o in nd.Options ?? new System.Collections.Generic.List<DialogueOptionDef>())
                if (!string.IsNullOrEmpty(o.Next) && DataRegistry.Dialogue(o.Next) == null) storyRefs = false;
        }
        Check(storyRefs, "story references valid (quests/npcs/dialogue/specials/uniques)");
        bool storyReach = true;
        foreach (var n in DataRegistry.StoryData.Npcs)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>();
            foreach (var gg in n.Greeting) stack.Push(gg.Node);
            while (stack.Count > 0)
            {
                string cur = stack.Pop();
                if (cur == null || !seen.Add(cur)) continue;
                var nd = DataRegistry.Dialogue(cur);
                if (nd == null) continue;
                if (!string.IsNullOrEmpty(nd.Next)) stack.Push(nd.Next);
                foreach (var o in nd.Options ?? new System.Collections.Generic.List<DialogueOptionDef>())
                    if (!string.IsNullOrEmpty(o.Next)) stack.Push(o.Next);
            }
            string pref = n.Id == "ithelryn" ? "ith_" : n.Id == "seraphina" ? "sera_" : n.Id + "_";
            foreach (var kv in DataRegistry.StoryData.Dialogues)
                if (kv.Key.StartsWith(pref) && !seen.Contains(kv.Key)) storyReach = false;
        }
        Check(storyReach, "all NPC dialogue nodes reachable from greeting entries");

        // v4 -> v5 migration: keeps class/skills/points/items/gems, derives chapter, fills mainline
        Story.Override = null;
        var v4 = SaveData.CreateNew("mage");
        v4.Version = 4;
        v4.Depth = 7; v4.Gold = 333; v4.Embers = 77; v4.SkillPoints = 3;
        v4.Skills["fireball"] = 4;
        v4.Gems["ruby"] = 2;
        v4.Inventory.Add(ItemGenerator.Create("sword_long", 5, ItemRarity.Rare, new Rng(2)));
        v4.DefeatedWarden = true;
        migrate?.Invoke(null, new object[] { v4 });
        sanitize?.Invoke(null, new object[] { v4 });
        Story.Override = v4;
        Check(v4.Version == Game.SaveVersion && v4.ClassId == "mage" && v4.SkillLevel("fireball") == 4 && v4.SkillPoints == 3
              && v4.Gold == 333 && v4.Embers == 77 && v4.Gems["ruby"] == 2 && v4.Inventory.Count == 1
              && v4.Chapter >= 3 && Story.IsQuestDone("mq1") && Story.IsQuestDone("mq0"),
            "save migration v4 -> v5 preserves v4 fields and derives chapter/quests");
        Story.Override = null;
        // v3 -> v4 -> v5 chain
        var v3s = SaveData.CreateNew("hunter");
        v3s.Version = 3; v3s.Depth = 10; v3s.SkillPoints = 1; v3s.Skills["h_magic_arrow"] = 3;
        v3s.Gems = null;
        migrate?.Invoke(null, new object[] { v3s });
        sanitize?.Invoke(null, new object[] { v3s });
        Story.Override = v3s;
        Check(v3s.Version == Game.SaveVersion && v3s.ClassId == "hunter" && v3s.SkillLevel("h_magic_arrow") == 3
              && v3s.Chapter >= 4 && v3s.Gems != null && Story.IsQuestDone("mq2"),
            "save migration v3 -> v4 -> v5 chain works");
        Story.Override = null;
        // v5 sanitize: bad quest ids, states, progress, chapter clamp
        var v5bad = SaveData.CreateNew("warrior");
        v5bad.Version = 5;
        v5bad.Chapter = 99;
        v5bad.StoryFlags = new List<string> { "a", "a", "", "b" };
        v5bad.Quests["no_such_quest"] = new QuestState { State = "weird" };
        v5bad.Quests["sq_pip_1"] = new QuestState { State = "weird", Progress = new Dictionary<string, int> { ["0"] = 999, ["5"] = 1 } };
        v5bad.NpcTalks["ghost"] = 5;
        sanitize?.Invoke(null, new object[] { v5bad });
        Check(v5bad.Chapter == 6 && v5bad.StoryFlags.Count == 2 && !v5bad.Quests.ContainsKey("no_such_quest")
              && v5bad.Quests["sq_pip_1"].State == "active" && v5bad.Quests["sq_pip_1"].Progress["0"] == 25
              && v5bad.Quests["sq_pip_1"].Progress.Count == 1 && !v5bad.NpcTalks.ContainsKey("ghost"),
            "v5 sanitize clamps chapter/state/progress/flags/npc talks");

        // new game: chapter 1, mq0 active; mq1 unlocks after intro (talk: moen -> mq0 done)
        var ng = SaveData.CreateNew("warrior");
        ng.Quests["mq0"] = new QuestState { State = "active" };
        Story.Override = ng;
        Check(ng.Chapter == 1 && Story.QuestState("mq0") == "active" && Story.QuestState("mq1") == "available",
            "new game: chapter 1, mq0 active, mq1 available");
        Story.OnDialogueClosed("moen");
        Check(Story.IsQuestDone("mq0"), "talking to moen completes mq0 (talk objective)");
        Story.Override = null;
        // boss kill auto-complete for mq1..mq4 and chapter progression
        var bossD = SaveData.CreateNew("warrior");
        Story.Override = bossD;
        bossD.Depth = 3;
        bossD.Quests["mq0"] = new QuestState { State = "done" };
        bossD.Quests["mq1"] = new QuestState { State = "active" };
        bossD.Depth = 3;
        int goldBefore = bossD.Gold, embersBefore = bossD.Embers, xpBefore = bossD.Xp;
        Story.OnEnemyKilled(null, false, true, "warden", 3);
        Story.Tick(); // Level calls Tick after the death dialogue closes
        Check(Story.IsQuestDone("mq1") && bossD.Chapter == 2 && bossD.Gold > goldBefore && bossD.Embers > embersBefore && bossD.Xp > xpBefore,
            "mq1 auto-completes on warden kill and advances chapter 2");
        // mq2, mq3, mq4 chain
        bossD.Quests["mq2"] = new QuestState { State = "active" };
        bossD.Depth = 6; Story.OnEnemyKilled(null, false, true, "butcher", 6); Story.Tick();
        Check(Story.IsQuestDone("mq2") && bossD.Chapter == 3, "mq2 auto-completes at depth 6");
        bossD.Quests["mq3"] = new QuestState { State = "active" };
        bossD.Depth = 9; Story.OnEnemyKilled(null, false, true, "overlord", 9); Story.Tick();
        Check(Story.IsQuestDone("mq3") && bossD.Chapter == 4 && bossD.SkillPoints >= 1, "mq3 auto-completes at depth 9 with skill point");
        bossD.Quests["mq4"] = new QuestState { State = "active" };
        bossD.Depth = 12; Story.OnEnemyKilled(null, false, true, "butcher", 12); Story.Tick();
        Check(Story.IsQuestDone("mq4") && bossD.Chapter == 5, "mq4 auto-completes at depth 12");
        // mq5 + ending -> chapter 6, ending seen, endless unlocked
        bossD.Quests["mq5"] = new QuestState { State = "active" };
        bossD.Depth = 15; Story.OnEnemyKilled(null, false, true, "warden", 15); Story.Tick();
        bossD.Chapter = 5; Story.SetFlagValue("ending_choice", "ember");
        Story.StartEnding();
        Check(Story.IsQuestDone("mq5") && bossD.Chapter == 6 && bossD.EndingSeen && bossD.UnlockedEndless && bossD.DefeatedWarden || bossD.Chapter == 6 && bossD.EndingSeen && bossD.UnlockedEndless,
            "ending sets chapter 6 / ending seen / endless unlocked");
        // the true-ending achievement (灰烬已冷) must actually unlock when the ending is reached
        Check(bossD.Achievements.Contains("ach_ending"), "true ending unlocks the 灰烬已冷 achievement");
        var endingGold = bossD.Gold;
        Story.StartEnding();
        Check(bossD.Gold == endingGold, "ending achievement reward is granted only once");
        Story.Override = null;

        // side quests: kill any 25 -> sq_pip_1 ready; craft 3 -> sq_greta_1; shop_buy 3 -> sq_pip_4; equip 3 rare -> sq_pip_3
        var sqD = g.Data;
        Story.Override = sqD;
        sqD.Quests["sq_pip_1"] = new QuestState { State = "active" };
        for (int i = 0; i < 25; i++) Story.OnEnemyKilled(null, false, false, "skeleton", 1);
        Check(Story.QuestState("sq_pip_1") == "ready", "sq_pip_1 ready after 25 kills");
        sqD.Quests["sq_greta_1"] = new QuestState { State = "active" };
        for (int i = 0; i < 3; i++) Story.OnCraft("upgrade");
        Check(Story.QuestState("sq_greta_1") == "ready", "sq_greta_1 ready after 3 crafts");
        sqD.Quests["sq_pip_4"] = new QuestState { State = "active" };
        for (int i = 0; i < 3; i++) Story.OnShopBuy("pip");
        Check(Story.QuestState("sq_pip_4") == "ready", "sq_pip_4 ready after 3 shop buys");
        sqD.Quests["sq_pip_3"] = new QuestState { State = "active" };
        sqD.Equipment["weapon"] = ItemGenerator.Create("sword_long", 5, ItemRarity.Rare, new Rng(11));
        sqD.Equipment["armor"] = ItemGenerator.Create("armor_chain", 5, ItemRarity.Rare, new Rng(12));
        sqD.Equipment["helm"] = ItemGenerator.Create("helm_iron", 5, ItemRarity.Rare, new Rng(13));
        Story.OnEquipChanged();
        Check(Story.QuestState("sq_pip_3") == "ready", "sq_pip_3 ready with 3 rare items equipped");
        sqD.Quests["sq_greta_2"] = new QuestState { State = "active" };
        for (int i = 0; i < 2; i++) Story.OnSocket("ruby");
        Check(Story.QuestState("sq_greta_2") == "ready", "sq_greta_2 ready after 2 socketed gems");
        sqD.Quests["sq_moen_1"] = new QuestState { State = "active" };
        sqD.Depth = 4; Story.OnFloorEntered(4);
        Check(Story.QuestState("sq_moen_1") == "ready", "sq_moen_1 ready at depth 4");
        // class quest gating: non-matching class locked
        var cqD = SaveData.CreateNew("warrior");
        Story.Override = cqD;
        cqD.Chapter = 3; cqD.Level = 10; cqD.Depth = 7;
        Check(Story.QuestState("cq_mage_1") == "locked" && Story.QuestState("cq_hunter_1") == "locked", "class quests locked for other classes");
        var mq = SaveData.CreateNew("mage");
        Story.Override = mq;
        mq.Chapter = 3; mq.Level = 10; mq.Depth = 7;
        Check(Story.QuestState("cq_mage_1") == "available", "class quest available for matching class");
        mq.Quests["cq_mage_1"] = new QuestState { State = "active" };
        mq.Skills["fireball"] = 6;
        Story.OnSkillChanged();
        Check(Story.QuestState("cq_mage_1") == "ready", "cq_mage_1 ready when a tree active skill reaches 6");
        // complete a side quest reward: gold/embers/xp/potions
        var rwD = SaveData.CreateNew("warrior");
        Story.Override = rwD;
        rwD.Quests["sq_moen_1"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 1 } };
        int g0 = rwD.Gold, e0 = rwD.Embers, x0 = rwD.Xp;
        Story.CompleteQuest("sq_moen_1");
        Check(Story.IsQuestDone("sq_moen_1") && rwD.Gold >= g0 + 100 && rwD.Xp == x0 + 100, "side quest reward granted on complete");
        // mq1 reward item granted into inventory
        var uniqD = SaveData.CreateNew("warrior");
        Story.Override = uniqD;
        uniqD.Quests["mq1"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 1 } };
        int inv0 = uniqD.Inventory.Count;
        Story.CompleteQuest("mq1");
        Check(uniqD.Inventory.Count > inv0 && uniqD.Chapter == 2, "mq1 reward item granted into inventory");
        Story.Override = null;

        // NPC floor selection determinism & class/chapter rules
        var gs = g.Data;
        Story.Override = null;
        gs.ClassId = "warrior"; gs.Chapter = 1;
        var npcs1 = Story.NpcsForFloor(1, "warrior", 4242);
        var npcs1b = Story.NpcsForFloor(1, "warrior", 4242);
        Check(npcs1.Count >= 1 && npcs1[0] == "moen" && string.Join(",", npcs1) == string.Join(",", npcs1b), "floor 1 spawns moen deterministically");
        gs.Chapter = 4;
        var npcs4 = Story.NpcsForFloor(10, "warrior", 4242);
        Check(npcs4.Contains("seraphina"), "chapter 4 main slot is seraphina");
        gs.Chapter = 3;
        var mageNpcs = Story.NpcsForFloor(7, "mage", 4242);
        var hunterNpcs = Story.NpcsForFloor(7, "hunter", 4242);
        Check(!Story.CanSpawn("ithelryn", 7, "hunter") && Story.CanSpawn("ithelryn", 7, "mage")
              && !Story.CanSpawn("cass", 7, "mage") && Story.CanSpawn("cass", 7, "hunter"), "class-specific NPCs restricted by class");
        Check(Story.CanSpawn("pip", 2, "warrior") && !Story.CanSpawn("pip", 1, "warrior") && !Story.CanSpawn("greta", 3, "warrior") && Story.CanSpawn("greta", 4, "warrior"),
            "NPC depth/chapter spawn rules respected");

        // conditions & greeting resolution
        var wD = g.Data;
        Story.Override = null;
        wD.ClassId = "warrior"; wD.Chapter = 2; wD.Depth = 5;
        wD.Quests.Clear(); wD.StoryFlags.Clear();
        var moen = DataRegistry.Npc("moen");
        Check(Story.ResolveGreeting(moen) == "moen_intro_1", "moen greeting starts with intro when intro_seen unset");
        wD.StoryFlags.Add("intro_seen");
        wD.Quests["mq2"] = new QuestState { State = "active" };
        Check(Story.ResolveGreeting(moen) == "moen_idle_ch2", "moen greeting picks chapter idle");
        wD.Quests["mq2"] = new QuestState { State = "done" };
        wD.Quests["mq3"] = new QuestState { State = "active" };
        Check(Story.ResolveGreeting(moen) == "moen_idle_ch2", "moen idle stays chapter-based");
        wD.Quests.Clear(); wD.StoryFlags.Clear(); wD.Chapter = 1;
        wD.Quests["sq_pip_1"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 25 } };
        Check(Story.HasTurnin("pip") && Story.QuestState("sq_pip_1") == "ready", "pip has turn-in marker when a quest is ready");
        wD.Quests.Clear();
        wD.Chapter = 1;
        Check(Story.HasOffer("pip") && !Story.HasTurnin("pip"), "pip has offer marker (!) when a side quest is available");
        // once node skip
        wD.StoryFlags.Add("dlg:moen_chat_past");
        wD.StoryFlags.Add("intro_seen");
        Check(Story.EvalWhen(System.Text.Json.JsonDocument.Parse("{\"flag\":\"intro_seen\"}").RootElement), "when flag eval true after setting flag");
        Check(!Story.EvalWhen(System.Text.Json.JsonDocument.Parse("{\"flag\":{\"id\":\"intro_seen\",\"not\":true}}").RootElement), "when flag not-eval works");
        // shop buy logic through panel data
        var shop = DataRegistry.StoryData.Shops["pip"];
        Check(shop != null && shop.Items.Count == 4 && shop.Items[0].Price == 30 && shop.Items[1].Price == 120 && shop.Items[2].Price == 90 && shop.Items[3].Price == 220,
            "pip shop data: 4 items with expected prices");
        // shop refresh must actually re-roll the random gear offers and cost gold
        gs.Gold = 500;
        ui.OpenShop("pip");
        var shopPanel = ui.Shop;
        string OfferSig(int row) { var o = shopPanel.DebugOffer(row); return o == null ? "null" : o.DisplayName + "|" + o.BaseId + "|" + o.Mods.Count; }
        string offerBefore = OfferSig(2) + ";" + OfferSig(3);
        int goldBeforeRefresh = gs.Gold;
        shopPanel.DebugRefresh();
        Check(gs.Gold == goldBeforeRefresh - 25 && shopPanel.RefreshCount == 1, "shop refresh charges gold");
        bool shopChanged = false;
        for (int k = 0; k < 4 && !shopChanged; k++)
        {
            if (OfferSig(2) + ";" + OfferSig(3) != offerBefore) shopChanged = true;
            else shopPanel.DebugRefresh();
        }
        Check(shopChanged, "shop refresh re-rolls the random gear offers");
        // buying a random-gear row delivers the displayed offer and restocks that row
        int invBeforeShop = gs.Inventory.Count;
        var offerBuy = shopPanel.DebugOffer(2);
        shopPanel.DebugBuy(2);
        Check(gs.Inventory.Count == invBeforeShop + 1 && gs.Inventory[gs.Inventory.Count - 1] == offerBuy
              && shopPanel.DebugOffer(2) != offerBuy, "shop buy delivers the displayed offer and restocks the row");
        ui.CloseShop();
        // elite drop rarity bonus must actually match the real drop rule (DropStats.RarityWeights)
        var eliteCheckSave = SaveData.CreateNew("warrior");
        Story.Override = eliteCheckSave;
        var ew = DropStats.RarityWeights(0f, false, false);
        var ewe = DropStats.RarityWeights(0f, false, true);
        Check(Mathf.Abs(ewe.rare - ew.rare * 1.25f) < 0.01f && Mathf.Abs(ewe.normal - ew.normal) < 0.01f,
            "elite rarity weight +25% rare matches the drop formula");
        int eliteRare = 0, normalRare = 0;
        var erng = new Rng(4242);
        for (int i = 0; i < 4000; i++)
        {
            if (ItemGenerator.RandomDrop(10, erng, 0f, false, "warrior", true).RarityEnum >= ItemRarity.Rare) eliteRare++;
            if (ItemGenerator.RandomDrop(10, erng, 0f, false, "warrior", false).RarityEnum >= ItemRarity.Rare) normalRare++;
        }
        Check(eliteRare > normalRare * 1.15f, "elite drops roll rare+ more often than normal monsters (real RandomDrop path)");
        Story.Override = null;

        // restore live state for the remaining regression checks
        gs.Depth = 1; gs.Chapter = 1; gs.ClassId = "warrior";
        gs.Quests.Clear(); gs.StoryFlags.Clear();
        gs.Depth = 1; gs.FloorSeed = 0;
        Story.Override = null;

        // v3 -> v4 migration keeps class / skills / attributes intact and initialises gems
        var v3 = SaveData.CreateNew("mage");
        v3.Version = 3;
        v3.Skills["fireball"] = 5;
        v3.Gems = null;
        v3.SkillPoints = 2;
        migrate?.Invoke(null, new object[] { v3 });
        sanitize?.Invoke(null, new object[] { v3 });
        Check(v3.Version == Game.SaveVersion && v3.ClassId == "mage" && v3.SkillLevel("fireball") == 5 && v3.SkillLevel("m_fire_bolt") == 1
              && v3.SkillPoints == 2 && v3.Gems != null, "save migration v3 -> v4 preserves skills & points");

        // deeper monsters & new elite affixes
        Check(DataRegistry.Monsters.ContainsKey("bone_knight") && DataRegistry.Monsters.ContainsKey("hellhound")
              && DataRegistry.Monsters.ContainsKey("wraith") && DataRegistry.Monsters.ContainsKey("deathknight"),
            "deeper monsters configured");
        Check(DataRegistry.Names.EliteIds.Contains("arcane") && DataRegistry.Names.EliteIds.Contains("vampiric")
              && DataRegistry.Names.EliteIds.Length == 12 && DataRegistry.Names.EliteIds.Contains("frostbound")
              && DataRegistry.Names.EliteIds.Contains("thundering") && DataRegistry.Names.EliteIds.Contains("colossal")
              && DataRegistry.Names.EliteIds.Contains("gilded")
              && DataRegistry.Names.ElitePrefixes.Length == 12 && DataRegistry.Names.EliteColors.Length == 12,
            "12 elite affixes configured (incl. frostbound/thundering/colossal/gilded)");
        var deepMap = DungeonGenerator.Generate(4242, 10);
        Check(deepMap.Spawns.Count > 0 && deepMap.Spawns.TrueForAll(sp => DataRegistry.Monsters.ContainsKey(sp.MonsterId)), "depth 10 generates valid spawns");
        bool shrineFound = false, shrineOnDepth1 = false;
        for (int shSeed = 0; shSeed < 25; shSeed++)
        {
            if (DungeonGenerator.Generate(1000 + shSeed, 5).ShrineCell.HasValue) shrineFound = true;
            if (DungeonGenerator.Generate(1000 + shSeed, 1).ShrineCell.HasValue) shrineOnDepth1 = true;
        }
        Check(shrineFound && !shrineOnDepth1, "shrine spawns on floors 2+ (never floor 1)");
        Check(DataRegistry.Modifiers.Count == 8 && DataRegistry.ModifierMap.ContainsKey("scorching") && DataRegistry.ModifierMap.ContainsKey("frenzy"),
            "8 floor modifiers loaded");
        bool modOnDepth1 = false, modValidDeep = true;
        var modsSeen = new HashSet<string>();
        for (int ms = 0; ms < 30; ms++)
        {
            var m1 = DungeonGenerator.Generate(2000 + ms, 1);
            if (!string.IsNullOrEmpty(m1.ModifierId)) modOnDepth1 = true;
            var m5 = DungeonGenerator.Generate(2000 + ms, 5);
            if (string.IsNullOrEmpty(m5.ModifierId) || !DataRegistry.ModifierMap.ContainsKey(m5.ModifierId)) modValidDeep = false;
            else modsSeen.Add(m5.ModifierId);
        }
        Check(!modOnDepth1 && modValidDeep && modsSeen.Count >= 5, "floor modifiers: none on floor 1, applied from floor 2 with variety");

        // three class creation & base attributes
        bool clsCreateOk = true;
        foreach (var cls in DataRegistry.Classes)
        {
            var cd0 = SaveData.CreateNew(cls.Id);
            if (cd0.ClassId != cls.Id || cd0.Strength != cls.BaseStr || cd0.Dexterity != cls.BaseDex
                || cd0.Vitality != cls.BaseVit || cd0.Energy != cls.BaseEnergy
                || cd0.SkillLevel(cls.StarterSkill) != 1) clsCreateOk = false;
        }
        Check(clsCreateOk, "three classes created with base attributes & starter skill");

        // panels open/close
        ui.Inventory.Visible = true;
        Check(ui.IsModalOpen, "inventory is modal");
        ui.CloseAllPanels();
        Check(!ui.IsModalOpen, "panels closed");
        ui.Gem.Visible = true;
        Check(ui.IsModalOpen, "gem panel is modal");
        ui.CloseAllPanels();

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
        sanitize?.Invoke(null, new object[] { loaded });
        Check(loaded.Inventory.Count == beforeCount - 1, "sanitize drops unknown base");

        // version migration (v1 -> v3) repairs old saves instead of crashing
        var oldSave = new SaveData { Version = 1, Hp = 0f, Embers = -5, Inventory = null, Equipment = null, Skills = null };
        migrate?.Invoke(null, new object[] { oldSave });
        sanitize?.Invoke(null, new object[] { oldSave });
        Check(oldSave.Version == Game.SaveVersion && oldSave.Hp < 0f && oldSave.Embers == 0 && oldSave.Inventory != null && oldSave.Equipment != null && oldSave.Skills != null && oldSave.ClassId == "warrior", "save migration v1 -> v3");

        // v2 -> v3: classes + skill trees, invested points preserved (refunded or kept), attributes rebased
        var v2 = new SaveData
        {
            Version = 2, Strength = 13, Dexterity = 10, Vitality = 12, Energy = 10, SkillPoints = 1, Hp = 50f, Mp = 20f,
            Skills = new Dictionary<string, int> { ["cleave"] = 2, ["fireball"] = 3, ["froststep"] = 1, ["whirlwind"] = 2 },
            Inventory = new List<ItemInstance>(), Equipment = new Dictionary<string, ItemInstance>(),
        };
        migrate?.Invoke(null, new object[] { v2 });
        sanitize?.Invoke(null, new object[] { v2 });
        var wcls = DataRegistry.ClassFor("warrior");
        Check(v2.Version == Game.SaveVersion && v2.ClassId == "warrior"
              && v2.SkillLevel("w_whirlwind") == 2 && v2.SkillLevel("w_bash") == 1
              && !v2.Skills.ContainsKey("whirlwind") && !v2.Skills.ContainsKey("cleave") && !v2.Skills.ContainsKey("fireball") && !v2.Skills.ContainsKey("froststep")
              && v2.SkillPoints == 7
              && v2.Strength == wcls.BaseStr + 3 && v2.Vitality == wcls.BaseVit + 2,
            "save migration v2 -> v3 preserves invested skill points & attributes");

        // sanitize clamps rank to 20 and drops/refunds invalid skills
        var rankCap = SaveData.CreateNew("warrior");
        rankCap.Skills["w_bash"] = 99;
        rankCap.Skills["unknown_skill_xyz"] = 5;
        rankCap.Skills["fireball"] = 4; // mage skill in warrior save -> refunded
        int spBefore = rankCap.SkillPoints;
        sanitize?.Invoke(null, new object[] { rankCap });
        Check(rankCap.SkillLevel("w_bash") == 20 && !rankCap.Skills.ContainsKey("unknown_skill_xyz")
              && !rankCap.Skills.ContainsKey("fireball") && rankCap.SkillPoints == spBefore + 4,
            "sanitize clamps rank 20 & refunds wrong-class skills");

        // prerequisite & synergy rules
        var prD = SaveData.CreateNew("warrior");
        prD.Level = 4;
        prD.SkillPoints = 20;
        prD.Skills.Clear();
        prD.Skills["w_bash"] = 1;
        Check(!DataRegistry.CanInvest(prD, DataRegistry.SkillMap["w_whirlwind"], out _), "prereq/level blocks w_whirlwind");
        prD.Level = 20;
        Check(!DataRegistry.CanInvest(prD, DataRegistry.SkillMap["w_whirlwind"], out string prReason) && prReason.Contains("前置"), "prereq blocks w_whirlwind at level 20");
        prD.Skills["w_frenzy"] = 1;
        Check(DataRegistry.CanInvest(prD, DataRegistry.SkillMap["w_whirlwind"], out _), "prerequisite unlocks w_whirlwind");
        prD.Skills["w_bash"] = 20;
        Check(!DataRegistry.CanInvest(prD, DataRegistry.SkillMap["w_bash"], out string capReason) && capReason.Contains("上限"), "max rank 20 enforced");
        prD.Skills["w_concentrate"] = 3;
        prD.Skills["w_berserk"] = 2;
        float synW = DataRegistry.SynergyPercent(DataRegistry.SkillMap["w_bash"], prD);
        Check(Mathf.Abs(synW - (3 * 8f + 2 * 5f)) < 0.01f && prD.SkillLevel("w_bash") == 20, "synergy computed without adding ranks");
        Check(DataRegistry.SynergyPercent(DataRegistry.SkillMap["w_double_swing"], prD) == 12f, "synergy from w_frenzy rank 1");

        // passive / weapon mastery / single active aura
        var stD = SaveData.CreateNew("warrior");
        stD.Level = 10;
        stD.Skills.Clear();
        stD.Skills["w_sword_mastery"] = 10;
        stD.Skills["w_iron_skin"] = 4;
        var stSword = stD.ComputeStats();
        Check(stSword.DamagePct >= 20f - 0.01f && stSword.DeadlyStrike >= 4f - 0.01f && stSword.AttackRating >= 200f - 0.01f
              && Mathf.Abs(stSword.Armor - 12f) < 0.01f, "passive mastery & defense stats applied");
        stD.Equipment["weapon"] = ItemGenerator.Create("axe_battle", 8, ItemRarity.Normal, new Rng(3));
        var stAxe = stD.ComputeStats();
        Check(stSword.DamagePct - stAxe.DamagePct >= 11.9f && stSword.AttackRating - stAxe.AttackRating >= 119f, "weapon mastery is weapon-type conditional");

        var auraA = SaveData.CreateNew("warrior");
        auraA.Skills.Clear(); auraA.Skills["w_shout"] = 4;
        var auraB = SaveData.CreateNew("warrior");
        auraB.Skills.Clear(); auraB.Skills["w_battle_orders"] = 2;
        var auraBoth = SaveData.CreateNew("warrior");
        auraBoth.Skills.Clear(); auraBoth.Skills["w_shout"] = 4; auraBoth.Skills["w_battle_orders"] = 2;
        var sA = auraA.ComputeStats(); var sB = auraB.ComputeStats(); var sBoth = auraBoth.ComputeStats();
        Check(sBoth.MaxHp == sA.MaxHp && sBoth.Armor == sA.Armor && sB.MaxHp > sA.MaxHp, "only strongest aura is active");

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
        // crafting must never destroy socketed gems/runes: sockets & runes carry over (clamped to the new cap)
        cd.Inventory.Clear();
        cd.Gems.Clear();
        var sockItem = ItemGenerator.Create("sword_short", 6, ItemRarity.Magic, crng);
        sockItem.SocketCount = 2;
        sockItem.Socketed.Add("ruby");
        sockItem.Socketed.Add("sapphire");
        cd.Inventory.Add(sockItem);
        bool rerollSockOk = Crafting.Apply(CraftAction.Reroll, 0, crng, out _)
              && cd.Inventory[0].Socketed.Count == 2 && cd.Inventory[0].Socketed[0] == "ruby" && cd.Inventory[0].Socketed[1] == "sapphire"
              && cd.Inventory[0].SocketCount >= 2;
        Check(rerollSockOk, "craft: reroll keeps socketed gems");
        bool upgradeSockOk = Crafting.Apply(CraftAction.Upgrade, 0, crng, out _)
              && cd.Inventory[0].RarityEnum == ItemRarity.Rare && cd.Inventory[0].Socketed.Count == 2;
        Check(upgradeSockOk, "craft: rarity upgrade keeps socketed gems");
        // runeword items keep their runeword through reroll (socketed runes + order preserved)
        cd.Inventory.Clear();
        cd.Gems.Clear();
        var rwSock = ItemGenerator.Create("sword_long", 8, ItemRarity.Rare, crng);
        rwSock.SocketCount = 3;
        rwSock.Socketed.Add("rune_el"); rwSock.Socketed.Add("rune_sol"); rwSock.Socketed.Add("rune_tir");
        rwSock.RunewordId = "rw_oath";
        cd.Inventory.Add(rwSock);
        bool rwKeep = Crafting.Apply(CraftAction.Reroll, 0, crng, out _) && cd.Inventory[0].RunewordId == "rw_oath" && cd.Inventory[0].Socketed.Count == 3;
        Check(rwKeep, "craft: reroll keeps socketed runeword");
        // gems that no longer fit the lower rarity socket cap are returned to the stash, never lost
        cd.Inventory.Clear();
        cd.Gems.Clear();
        var overSock = ItemGenerator.Create("armor_leather", 6, ItemRarity.Rare, crng);
        overSock.SocketCount = 3;
        overSock.Socketed.Add("ruby"); overSock.Socketed.Add("sapphire"); overSock.Socketed.Add("topaz");
        cd.Inventory.Add(overSock);
        // unique cap is 2 sockets -> 3rd gem must be refunded to the stash
        bool overOk = Crafting.Apply(CraftAction.ForgeUnique, 0, crng, out _)
              && cd.Inventory[0].RarityEnum == ItemRarity.Unique
              && cd.Inventory[0].Socketed.Count == 2 && cd.Gems.TryGetValue("topaz", out int refunded) && refunded == 1;
        Check(overOk, "craft: overflow gems returned to stash on socket cap shrink");
        // unique items can no longer be rerolled (it used to strip their unique mods)
        cd.Inventory.Clear();
        cd.Inventory.Add(ItemGenerator.MakeUnique(DataRegistry.UniqueMap["ember_ring"], crng));
        Check(Crafting.CannotApply(CraftAction.Reroll, cd.Inventory[0], cd) != null
              && !Crafting.Apply(CraftAction.Reroll, 0, crng, out _) && cd.Inventory[0].RarityEnum == ItemRarity.Unique,
            "craft: unique items cannot be rerolled");
        // forge enhancement (+1..+5): stats, suffix, cost, cap, sanitize
        int prevGoldEnh = cd.Gold, prevEmbersEnh = cd.Embers;
        cd.Gold = 10000; cd.Embers = 1000;
        cd.Inventory.Clear();
        cd.Inventory.Add(ItemGenerator.Create("sword_long", 8, ItemRarity.Magic, crng));
        var enhBase = SaveData.CreateNew("warrior").ComputeStats();
        int beforeGoldEnh = cd.Gold, beforeEmbersEnh = cd.Embers;
        bool enh1 = Crafting.Apply(CraftAction.Enhance, 0, crng, out _) && cd.Inventory[0].Upgrade == 1;
        var enhWearer = SaveData.CreateNew("warrior");
        enhWearer.Equipment["weapon"] = cd.Inventory[0];
        var enhStats = enhWearer.ComputeStats();
        Check(enh1 && cd.Gold < beforeGoldEnh && cd.Embers < beforeEmbersEnh && cd.Inventory[0].DisplayName.Contains("+1")
              && enhStats.DamageFlat >= enhBase.DamageFlat + 2f && enhStats.SpellPower >= enhBase.SpellPower + 1f
              && ItemGenerator.CombinedMods(cd.Inventory[0]).ContainsKey("damageFlat"),
            "forge enhance: +1 applies stats, cost & +1 suffix");
        for (int ek = 0; ek < 6; ek++) Crafting.Apply(CraftAction.Enhance, 0, crng, out _);
        Check(cd.Inventory[0].Upgrade == ItemInstance.MaxUpgrade && Crafting.CannotApply(CraftAction.Enhance, cd.Inventory[0], cd) != null,
            "forge enhance caps at +5");
        cd.Inventory.Clear();
        cd.Inventory.Add(ItemGenerator.Create("armor_plate", 8, ItemRarity.Rare, crng));
        cd.Inventory[0].Upgrade = ItemInstance.MaxUpgrade;
        var enhArmorWearer = SaveData.CreateNew("warrior");
        enhArmorWearer.Equipment["armor"] = cd.Inventory[0];
        var enhArmorStats = enhArmorWearer.ComputeStats();
        Check(enhArmorStats.Armor >= enhBase.Armor + 30f && enhArmorStats.MaxHp >= enhBase.MaxHp + 39f,
            "forge enhance armor grants armor & hp per level");
        var upSave = SaveData.CreateNew("warrior");
        var upItem = ItemGenerator.Create("sword_short", 3, ItemRarity.Magic, crng);
        upItem.Upgrade = 99;
        upSave.Inventory.Add(upItem);
        sanitize?.Invoke(null, new object[] { upSave });
        Check(upSave.Inventory.Count == 1 && upSave.Inventory[0].Upgrade == ItemInstance.MaxUpgrade, "sanitize clamps upgrade level to +5");
        cd.Gold = prevGoldEnh; cd.Embers = prevEmbersEnh;
        cd.Inventory.Clear();
        for (int k = 0; k < 3; k++) cd.Inventory.Add(ItemGenerator.Create("ring_bronze", 6, ItemRarity.Rare, crng));
        var rec1 = DataRegistry.Crafting.CubeRecipes.Find(r => r.Id == "rare_rings_to_unique");
        Check(rec1 != null && Crafting.ApplyCube(rec1, crng, out _) && cd.Inventory.Count == 1 && cd.Inventory[0].Slot == "ring" && cd.Inventory[0].RarityEnum == ItemRarity.Unique, "cube: 3 rare rings -> unique ring");
        cd.Inventory.Clear();
        for (int k = 0; k < 3; k++) cd.Inventory.Add(ItemGenerator.Create("sword_short", 6, ItemRarity.Magic, crng));
        var rec2 = DataRegistry.Crafting.CubeRecipes.Find(r => r.Id == "magic3_to_rare");
        Check(rec2 != null && Crafting.ApplyCube(rec2, crng, out _) && cd.Inventory.Count == 1 && cd.Inventory[0].RarityEnum == ItemRarity.Rare && cd.Inventory[0].BaseId == "sword_short", "cube: 3 same-base magic -> rare");
        cd.Inventory.Clear();
        for (int k = 0; k < 3; k++) cd.Inventory.Add(ItemGenerator.Create("sword_short", 7, ItemRarity.Rare, crng));
        var rec3 = DataRegistry.Crafting.CubeRecipes.Find(r => r.Id == "rare_same_base_to_unique");
        Check(rec3 != null && Crafting.ApplyCube(rec3, crng, out _) && cd.Inventory.Count == 1 && cd.Inventory[0].RarityEnum == ItemRarity.Unique && cd.Inventory[0].BaseId == "sword_short",
            "cube: 3 same-base rares -> same-base unique");
        cd.Inventory.Clear();
        for (int k = 0; k < 3; k++) cd.Inventory.Add(ItemGenerator.Create(k == 0 ? "ring_bronze" : "ring_bronze", 8, ItemRarity.Rare, crng));
        var rec4 = DataRegistry.Crafting.CubeRecipes.Find(r => r.Id == "rare_slot_reroll");
        Check(rec4 != null && Crafting.ApplyCube(rec4, crng, out _) && cd.Inventory.Count == 1 && cd.Inventory[0].Slot == "ring" && cd.Inventory[0].RarityEnum == ItemRarity.Rare && cd.Inventory[0].Ilvl >= 10,
            "cube: 3 same-slot rares -> higher-ilvl rare");
        cd.Inventory.Clear();
        cd.Inventory.Add(ItemGenerator.MakeUnique(DataRegistry.UniqueMap["ember_ring"], crng));
        cd.Inventory.Add(ItemGenerator.MakeUnique(DataRegistry.UniqueMap["ember_ring"], crng));
        var rec5 = DataRegistry.Crafting.CubeRecipes.Find(r => r.Id == "unique_slot_reroll");
        Check(rec5 != null && Crafting.ApplyCube(rec5, crng, out _) && cd.Inventory.Count == 1 && cd.Inventory[0].Slot == "ring" && cd.Inventory[0].RarityEnum == ItemRarity.Unique,
            "cube: 2 same-slot uniques -> random unique ring");
        // equipment comparison simulation
        var cmp = g.Data.ComputeStatsWith(ItemGenerator.Create("axe_battle", 8, ItemRarity.Rare, crng));
        Check(cmp.WeaponAps > 0f && g.Data.ComputeStatsWith(null) != null, "comparison stats simulation");
        // attribute / skill point reset (respec) uses class base attributes
        var rs = SaveData.CreateNew("mage");
        var mcls = DataRegistry.ClassFor("mage");
        rs.StatPoints = 5; rs.Strength += 3; rs.Vitality += 2; rs.StatPoints -= 5;
        int refundStats = rs.ResetAttributes();
        Check(refundStats == 5 && rs.StatPoints == 5 && rs.Strength == mcls.BaseStr && rs.Vitality == mcls.BaseVit, "respec: attributes refunded to class base");
        rs.Skills["m_fire_bolt"] = 4; rs.Skills["fireball"] = 3; rs.Skills["m_meteor"] = 2;
        int refundSkills = rs.ResetSkills();
        Check(refundSkills == 8 && rs.SkillPoints == 8 && rs.SkillLevel("m_fire_bolt") == 1 && rs.SkillLevel("fireball") == 0 && rs.SkillLevel("m_meteor") == 0, "respec: skills refunded (starter rank 1 kept, others cleared)");
        Check(SaveData.RespecCost(1) > 0, "respec cost defined");

        // visual equipment layers
        var sd = SaveData.CreateNew();
        sd.Equipment["weapon"] = ItemGenerator.Create("greatsword", 10, ItemRarity.Unique, crng);
        sd.Equipment["armor"] = ItemGenerator.Create("armor_plate", 10, ItemRarity.Rare, crng);
        sd.Equipment["offhand"] = ItemGenerator.Create("shield_iron", 7, ItemRarity.Magic, crng);
        sd.Equipment["helm"] = ItemGenerator.Create("helm_iron", 5, ItemRarity.Rare, crng);
        sd.Equipment["boots"] = ItemGenerator.Create("boots_leather", 5, ItemRarity.Normal, crng);
        var skin = HeroSprite.Get(sd);
        Check(skin != null && skin.GetWidth() == HeroSprite.TexCell * HeroSprite.Cols && skin.GetHeight() == HeroSprite.TexCell * HeroSprite.Rows, "hero sprite generated for equipment variants");

        // fresh start in the persistent open world, then exercise every active/summon skill effect
        g.RetryFloor();
        var lv2 = g.Level;
        var p2 = lv2?.Player;
        Check(lv2 != null && p2 != null, "fresh floor after retry");
        if (p2 != null)
        {
            // floor modifier applies to player stats and is removed when cleared
            string prevModId = lv2.ModifierId;
            lv2.ModifierId = "scorching";
            p2.RecalcStats(full: false);
            float modFire = p2.Stats.FireDmgPct;
            lv2.ModifierId = prevModId;
            p2.RecalcStats(full: false);
            Check(modFire >= p2.Stats.FireDmgPct + 24.9f, "floor modifier increases player fire damage");
            foreach (var cls in DataRegistry.Classes)
            {
                g.Data.ClassId = cls.Id;
                p2.RecalcStats(full: true);
                int executed = 0;
                foreach (var def in DataRegistry.ActiveSkills(cls.Id))
                {
                    p2.ResetCastStateForTest();
                    p2.Mp = p2.MaxMp;
                    p2.RunSkillEffectForTest(def, 1, p2.Position + Vector2.Right * 90f);
                    executed++;
                }
                Check(executed == DataRegistry.ActiveSkills(cls.Id).Count && executed >= 9, "all active skills execute: " + cls.Id);
            }
            // special-effect proc executes on the live level (forced 100% chance)
            p2.Stats.Specials.Add(new SpecialEffectDef
            {
                Id = "smoke_proc", Name = "测试新星", Trigger = "onhit", Chance = 100f,
                Effect = "nova", DamageType = "fire", Base = 5f, Radius = 40f,
            });
            p2.TriggerSpecialProcs("onhit");
            Check(true, "special effect proc nova executes");
            p2.Stats.Specials.Add(new SpecialEffectDef { Id = "smoke_chain", Name = "测试连锁", Trigger = "onhit", Chance = 100f, Effect = "chain_lightning", DamageType = "lightning", Base = 12f, Radius = 120f });
            var chainTarget = lv2.SpawnEnemy("golem", p2.Position + new Vector2(30, 0));
            chainTarget.Hp = 5000f; chainTarget.MaxHp = 5000f;
            p2.TriggerSpecialProcs("onhit");
            Check(chainTarget.Hp < 5000f, "special effect chain_lightning hits nearby enemy");
            lv2.Enemies.Remove(chainTarget);
            chainTarget.QueueFree();
            p2.Stats.Specials.Add(new SpecialEffectDef { Id = "smoke_heal", Name = "测试回复", Trigger = "onhurt", Chance = 100f, Effect = "heal_pct", Value = 10f });
            p2.Hp = p2.MaxHp * 0.5f;
            p2.TriggerSpecialProcs("onhurt");
            Check(p2.Hp > p2.MaxHp * 0.58f, "special effect heal_pct heals on hurt");
            p2.Hp = p2.MaxHp;

            // elemental reactions: 燃爆 (fire on poisoned) & 冻结 (cold on chilled)
            var rx = lv2.SpawnEnemy("golem", p2.Position + new Vector2(48, 0));
            rx.Hp = 5000f; rx.MaxHp = 5000f;
            p2.ApplyPlayerDamage(rx, new DamageInfo { Amount = 24f, Type = DamageType.Poison, IsSkill = true }, true, allowProc: false);
            bool rxPoisoned = rx.HasPoison;
            float rxBefore = rx.Hp;
            // bypass random hit: direct TakeDamage is deterministic for skills
            rx.TakeDamage(24f, DamageType.Fire, p2, false, true);
            Check(rxPoisoned && !rx.HasPoison && rxBefore - rx.Hp > 24f, "reaction 燃爆: fire on poisoned target detonates poison");
            rx.Hp = 5000f;
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            bool rxChilled = rx.IsChilled;
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            Check(rxChilled && !rx.IsChilled && rx.IsStunned, "reaction 冻结: second cold hit freezes chilled target");
            Check(Achievements.Progress("ach_reaction_30") >= 2, "reaction events count toward 元素共鸣 achievement");
            // cold mastery passive extends freeze duration
            g.Data.Skills["m_cold_mastery"] = 10;
            rx.StunTimeLeftResetForTest();
            rx.Hp = 5000f;
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            Check(rx.StunTimeLeft > 2.0f, "cold mastery extends freeze duration");
            g.Data.Skills.Remove("m_cold_mastery");
            // extended reactions: 蒸爆 (fire on chilled), 导电 (lightning on chilled), 腐蚀 (poison on burning)
            rx.StunTimeLeftResetForTest();
            rx.Hp = 5000f;
            rx.TakeDamage(20f, DamageType.Fire, p2, false, true);
            float fireBaseDrop = 5000f - rx.Hp;
            rx.StunTimeLeftResetForTest();
            rx.Hp = 5000f;
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            rx.Hp = 5000f;
            rx.TakeDamage(20f, DamageType.Fire, p2, false, true);
            Check(!rx.IsChilled && 5000f - rx.Hp > fireBaseDrop + 3f, "reaction 蒸爆: fire on chilled target bursts");
            rx.StunTimeLeftResetForTest();
            var neighborTarget = lv2.SpawnEnemy("golem", rx.Position + new Vector2(22, 0));
            neighborTarget.Hp = 5000f; neighborTarget.MaxHp = 5000f;
            rx.Hp = 5000f;
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            rx.TakeDamage(20f, DamageType.Lightning, p2, false, true);
            Check(!rx.IsChilled && neighborTarget.Hp < 5000f, "reaction 导电: lightning on chilled chains to nearby enemy");
            lv2.Enemies.Remove(neighborTarget);
            neighborTarget.QueueFree();
            rx.StunTimeLeftResetForTest();
            rx.Hp = 5000f;
            rx.TakeDamage(12f, DamageType.Fire, p2, false, true);
            rx.TakeDamage(20f, DamageType.Poison, p2, false, true);
            Check(!rx.HasBurn && rx.WeakenedTimeLeft > 0f, "reaction 腐蚀: poison on burning target weakens");
            rx.StunTimeLeftResetForTest();
            rx.Hp = 5000f;

            // class linkages: warrior war cry buffs physical damage against afflicted targets
            rx.StunTimeLeftResetForTest();
            rx.Hp = 5000f;
            rx.TakeDamage(20f, DamageType.Physical, p2, false, true);
            float physBase = 5000f - rx.Hp;
            g.Data.Skills["w_war_cry"] = 10;
            rx.Hp = 5000f;
            rx.TakeDamage(20f, DamageType.Poison, p2, false, true);
            rx.Hp = 5000f;
            rx.TakeDamage(20f, DamageType.Physical, p2, false, true);
            float physBoost = 5000f - rx.Hp;
            Check(physBoost > physBase * 1.12f, "warcry passive boosts physical damage vs afflicted targets");
            g.Data.Skills.Remove("w_war_cry");
            // hunter: plague javelin extends poison, freezing arrow extends freeze
            rx.Hp = 5000f;
            rx.TakeDamage(20f, DamageType.Fire, p2, false, true); // detonate the poison and clear it
            g.Data.Skills["h_plague_javelin"] = 10;
            rx.Hp = 5000f;
            rx.TakeDamage(20f, DamageType.Poison, p2, false, true);
            Check(rx.PoisonTimeLeft > 6.0f, "plague javelin passive extends poison duration");
            g.Data.Skills.Remove("h_plague_javelin");
            rx.StunTimeLeftResetForTest();
            g.Data.Skills["h_freezing_arrow"] = 10;
            rx.Hp = 5000f;
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            rx.TakeDamage(12f, DamageType.Cold, p2, false, true);
            Check(rx.StunTimeLeft > 1.9f, "freezing arrow passive extends freeze duration");
            g.Data.Skills.Remove("h_freezing_arrow");

            // slow / weaken timers must actually expire (used to stay applied forever)
            rx.StunTimeLeftResetForTest();
            rx.Hp = 5000f;
            rx.ApplySlow(2f);
            float slowSpeed = rx.SpeedForTest;
            rx.AdvanceStatusForTest(2.1f);
            Check(rx.SlowTimeLeft <= 0f && rx.SpeedForTest > slowSpeed + 1f,
                "enemy slow expires after its duration");
            rx.ApplyWeaken(2f, 40f);
            float weakDmg = rx.WeakenedForTest(100f);
            rx.AdvanceStatusForTest(2.1f);
            Check(rx.WeakenedTimeLeft <= 0f && rx.WeakenedForTest(100f) > weakDmg + 1f,
                "enemy weaken expires after its duration");

            lv2.Enemies.Remove(rx);
            rx.QueueFree();

            // an enemy projectile stopped by terrain must not hurt the player across the floor
            Vector2 wallPos = Vector2.Zero;
            bool wallFound = false;
            for (int wy = 0; wy < lv2.Map.H && !wallFound; wy++)
                for (int wx = 0; wx < lv2.Map.W && !wallFound; wx++)
                    if (lv2.Map.Tiles[wx, wy] == 2) { wallPos = lv2.Map.CellCenter(new Vector2I(wx, wy)); wallFound = true; }
            float hpBeforeWallShot = p2.Hp;
            var wallShot = lv2.SpawnProjectile(wallPos, Vector2.Zero, false, 999f, DamageType.Fire, false, 0f, 5f, "fx/fireball.png", 2, 2, 10f, 2f);
            wallShot._Process(0.016f);
            Check(wallFound && Mathf.Abs(p2.Hp - hpBeforeWallShot) < 0.01f,
                "enemy projectile blocked by terrain does not damage the player");
            if (IsInstanceValid(wallShot)) wallShot.QueueFree();

            // trial shrine: spawns guards, clears and grants reward
            int embersBeforeTrial = g.Data.Embers;
            var trialShrine = new Shrine { Level = lv2, Position = p2.Position + new Vector2(0, 42), ForcedKind = 3 };
            var prevShrine = lv2.Shrine;
            lv2.AddChild(trialShrine);
            lv2.Shrine = trialShrine;
            int enemiesBeforeTrial = lv2.Enemies.Count;
            trialShrine.Activate();
            int expectGuards = Shrine.TrialGuardCount(lv2.Depth);
            bool trialStarted = trialShrine.TrialActive && lv2.Enemies.Count >= enemiesBeforeTrial + expectGuards;
            var trialGuards = new List<Enemy>();
            for (int gi = enemiesBeforeTrial; gi < lv2.Enemies.Count; gi++) trialGuards.Add(lv2.Enemies[gi]);
            foreach (var tg in trialGuards) if (IsInstanceValid(tg) && !tg.Dead) tg.TakeDamage(999999f, DamageType.Physical, p2, false, true);
            bool relicPanelOpened = g.Ui.RelicChoice != null && g.Ui.RelicChoice.Visible && g.Ui.RelicChoice.ChoiceCount > 0;
            if (relicPanelOpened) g.Ui.RelicChoice.DebugChoose(0);
            Check(relicPanelOpened && Relics.HeldCount(g.Data) >= 1, "trial clear offers a relic choice and grants the picked relic");
            // relics: grant / cap / stats / sanitize / trial flow
            var relicD = SaveData.CreateNew("warrior");
            var relicBase = relicD.ComputeStats();
            Check(DataRegistry.Relics.Count == 12 && DataRegistry.RelicMap.ContainsKey("flame_heart"), "12 relics loaded");
            Check(Relics.Grant(relicD, "flame_heart") && Relics.IsHeld(relicD, "flame_heart") && relicD.SeenRelics.Contains("flame_heart")
                  && !Relics.Grant(relicD, "flame_heart"), "relic grant is idempotent");
            var relicAfter = relicD.ComputeStats();
            Check(relicAfter.FireDmgPct >= relicBase.FireDmgPct + 19.9f, "held relic applies its mods to stats");
            var relicChoices = Relics.PickChoices(relicD, 2, 123);
            Check(relicChoices.Count == 2 && !relicChoices.Contains("flame_heart"), "relic choices exclude held relics");
            for (int rc = 0; rc < 10; rc++) Relics.Grant(relicD, DataRegistry.Relics[rc].Id);
            Check(Relics.HeldCount(relicD) == Relics.MaxHeld && Relics.PickChoices(relicD, 2, 5).Count == 0, "relic cap 6 enforced");
            var relicBad = SaveData.CreateNew("warrior");
            relicBad.Relics = new List<string> { "flame_heart", "bad_relic", "flame_heart" };
            sanitize?.Invoke(null, new object[] { relicBad });
            Check(relicBad.Relics.Count == 1 && relicBad.Relics[0] == "flame_heart", "sanitize cleans unknown/duplicate relics");
            var relicClear = SaveData.CreateNew("warrior");
            Relics.Grant(relicClear, "flame_heart");
            Relics.ClearHeld(relicClear);
            Check(Relics.HeldCount(relicClear) == 0, "relics cleared on run end");

            Check(trialStarted && !trialShrine.TrialActive && g.Data.Embers > embersBeforeTrial
                  && Shrine.TrialGuardMonster(10) == "deathknight" && DataRegistry.Monsters.ContainsKey(Shrine.TrialGuardMonster(6))
                  && Achievements.Progress("ach_trial_3") >= 1 && Achievements.Progress("ach_shrine_10") >= 1,
                "trial shrine spawns guards and rewards on clear");
            lv2.Enemies.RemoveAll(x => !IsInstanceValid(x) || x.Dead);
            lv2.Shrine = prevShrine;
            trialShrine.QueueFree();

            // campfire rest: heals 50% once per floor
            if (lv2.Campfire != null && IsInstanceValid(lv2.Campfire))
            {
                p2.Hp = p2.MaxHp * 0.2f;
                p2.Mp = p2.MaxMp * 0.2f;
                lv2.Campfire.Rest();
                bool restedOnce = lv2.Campfire.Rested && p2.Hp >= p2.MaxHp * 0.65f && p2.Mp >= p2.MaxMp * 0.65f;
                float hpAfterRest = p2.Hp;
                p2.Hp = p2.MaxHp * 0.3f;
                lv2.Campfire.Rest();
                Check(restedOnce && Mathf.Abs(p2.Hp - p2.MaxHp * 0.3f) < 0.5f, "campfire rest heals 50% once per floor");
                p2.Hp = p2.MaxHp;
            }

            // QoL: auto-potion toggle triggers below 30% HP
            bool prevAutoPotion = GameSettings.AutoPotion;
            var pd = p2.Data ?? g.Data;
            int prevPotions = pd.Potions;
            GameSettings.AutoPotion = true;
            pd.Potions = 2;
            p2.Hp = p2.MaxHp * 0.15f;
            bool drankAuto = p2.TryAutoPotion();
            Check(drankAuto && pd.Potions == 1 && p2.Hp > p2.MaxHp * 0.2f, "QoL auto-potion triggers under 30% hp");
            GameSettings.AutoPotion = prevAutoPotion;
            pd.Potions = prevPotions;
            p2.Hp = p2.MaxHp;

            // restore warrior test state
            g.Data.ClassId = "warrior";
            p2.RecalcStats(full: true);
        }

        // ---- v6: difficulty / achievements / codex / drop stats ----
        Check(DataRegistry.Difficulties.Count == 3 && DataRegistry.DifficultyMap.ContainsKey("normal")
              && DataRegistry.DifficultyMap.ContainsKey("nightmare") && DataRegistry.DifficultyMap.ContainsKey("hell"),
            "difficulty data: normal / nightmare / hell loaded");
        Check(DataRegistry.Achievements.Count >= 40 && DataRegistry.Achievements.Count <= 90, "achievements data loaded (~44)");
        string fitted = Hud.FitText("这是一段特别特别长的成就描述文字用来验证不会超出边框宽度", 10, 100f);
        Check(fitted.EndsWith("…") && UiKit.TextSize(fitted, 10).X <= 101f, "achievement toast text truncation fits width");
        bool achRefs = true;
        foreach (var a in DataRegistry.Achievements)
        {
            if (string.IsNullOrEmpty(a.Id) || string.IsNullOrEmpty(a.Name) || string.IsNullOrEmpty(a.Event)) achRefs = false;
            if (a.Target <= 0) achRefs = false;
        }
        Check(achRefs, "achievement defs have id/name/event/target");

        // difficulty multipliers applied to enemies (same floor, different difficulty)
        var eDiffSave = SaveData.CreateNew("warrior");
        eDiffSave.Difficulty = "normal";
        Story.Override = eDiffSave;
        var monDef = DataRegistry.Monsters["shaman"];
        // Probe enemies are standalone Nodes (never added to the tree) and must be freed
        // explicitly, otherwise Godot reports them as leaked CanvasItem/ObjectDB instances.
        var enN = new Enemy { Level = null };
        enN.Init(monDef, 1, false, new Rng(1));
        float hpN = enN.MaxHp, dmgN = enN.DmgMinTest, defN = enN.Defense, xpN = enN.XpValue;
        eDiffSave.Difficulty = "hell";
        var enH = new Enemy { Level = null };
        enH.Init(monDef, 1, false, new Rng(1));
        var dNormal = Difficulty.Get("normal"); var dHell = Difficulty.Get("hell");
        float ratioHp = enH.MaxHp / Mathf.Max(1f, hpN);
        float ratioDmg = enH.DmgMinTest / Mathf.Max(0.01f, dmgN);
        float ratioDef = enH.Defense / Mathf.Max(0.01f, defN);
        float ratioXp = enH.XpValue / Mathf.Max(1f, xpN);
        enN.Free();
        enH.Free();
        Check(Mathf.Abs(ratioHp - dHell.MonsterHp / dNormal.MonsterHp) < 0.02f
              && Mathf.Abs(ratioDmg - dHell.MonsterDmg / dNormal.MonsterDmg) < 0.02f
              && Mathf.Abs(ratioDef - dHell.MonsterDefense / dNormal.MonsterDefense) < 0.02f
              && Mathf.Abs(ratioXp - dHell.MonsterXp / dNormal.MonsterXp) < 0.06f,
            "difficulty scales monster hp/dmg/defense/xp");
        // boss & elite scaling
        var bossDef = DataRegistry.Monsters["warden"];
        eDiffSave.Difficulty = "normal";
        var bn = new Enemy { Level = null }; bn.Init(bossDef, 3, false, new Rng(1));
        eDiffSave.Difficulty = "nightmare";
        var bnm = new Enemy { Level = null }; bnm.Init(bossDef, 3, false, new Rng(1));
        float bossHpN = bn.MaxHp, bossDmgN = bn.DmgMinTest, bossHpNm = bnm.MaxHp, bossDmgNm = bnm.DmgMinTest;
        bn.Free();
        bnm.Free();
        Check(bossHpNm > bossHpN * 1.2f && bossDmgNm > bossDmgN * 1.1f, "difficulty scales boss hp/dmg");
        // resist scaling
        eDiffSave.Difficulty = "hell";
        var enRes = new Enemy { Level = null }; enRes.Init(DataRegistry.Monsters["shaman"], 2, false, new Rng(1));
        bool enResOk = enRes != null;
        enRes.Free();
        Check(Difficulty.Get("hell").MonsterResist > 0 && enResOk, "difficulty resist config present");
        // drop rarity weights with difficulty
        eDiffSave.Difficulty = "normal";
        var rwN = DropStats.RarityWeights(0f, false);
        eDiffSave.Difficulty = "hell";
        var rwH = DropStats.RarityWeights(0f, false);
        Check(rwH.unique / rwH.normal > rwN.unique / rwN.normal * 1.5f && rwH.rare / rwH.normal > rwN.rare / rwN.normal * 1.5f,
            "difficulty increases rare/unique drop weights");
        Check(DropStats.ItemDropChance(false, false, 0f, 5) > 0f && DropStats.ItemDropChance(true, false, 0f, 5) == 1f, "drop chance helpers");

        // difficulty unlock chain + switch
        var dSave = SaveData.CreateNew("warrior");
        Story.Override = dSave;
        Check(!Difficulty.IsUnlocked("nightmare") && Difficulty.IsUnlocked("normal"), "nightmare locked by default");
        Check(!Difficulty.SwitchTo("nightmare", false), "cannot switch to locked difficulty");
        dSave.Difficulty = "normal";
        Difficulty.MarkCleared();
        Check(Difficulty.IsUnlocked("nightmare") && !Difficulty.IsUnlocked("hell"), "clearing normal unlocks nightmare");
        dSave.Difficulty = "nightmare";
        Difficulty.MarkCleared();
        Check(Difficulty.IsUnlocked("hell"), "clearing nightmare unlocks hell");
        Check(Difficulty.SwitchTo("hell", false) && dSave.Difficulty == "hell", "switch to unlocked difficulty");
        Check(!Difficulty.SwitchTo("bogus", false), "invalid difficulty rejected");

        // v5 -> v6 migration preserves v5 fields & adds new ones
        var v5 = SaveData.CreateNew("mage");
        v5.Version = 5;
        v5.Chapter = 4; v5.Depth = 12; v5.Gold = 777; v5.Embers = 88; v5.SkillPoints = 2;
        v5.Skills["fireball"] = 5; v5.Gems["ruby"] = 3;
        v5.Quests["mq1"] = new QuestState { State = "done" };
        v5.Quests["mq3"] = new QuestState { State = "done" };
        v5.StoryFlags.Add("ending_seen");
        v5.NpcTalks["moen"] = 4;
        v5.EndingSeen = true; v5.UnlockedEndless = true;
        v5.Difficulty = null; v5.UnlockedDifficulties = null;
        migrate?.Invoke(null, new object[] { v5 });
        sanitize?.Invoke(null, new object[] { v5 });
        Check(v5.Version == Game.SaveVersion && v5.ClassId == "mage" && v5.Chapter == 4 && v5.Depth == 12
              && v5.Gold == 777 && v5.Embers == 88 && v5.SkillPoints == 2 && v5.SkillLevel("fireball") == 5
              && v5.Gems["ruby"] == 3 && v5.Quests["mq1"].State == "done" && v5.NpcTalks["moen"] == 4
              && v5.EndingSeen && v5.UnlockedEndless && v5.StoryFlags.Contains("ending_seen")
              && v5.Difficulty == "normal" && v5.UnlockedDifficulties.Contains("normal") && v5.UnlockedDifficulties.Contains("nightmare")
              && v5.Achievements != null && v5.SeenMonsters != null && v5.DropCounts != null,
            "v5 -> v6 migration preserves v5 fields and initializes v6");
        // v6 sanitize clamps invalid difficulty / unknown ids
        var v6bad = SaveData.CreateNew("warrior");
        v6bad.Version = 6;
        v6bad.Difficulty = "nightmare";
        v6bad.UnlockedDifficulties = new List<string> { "normal", "bogus", "normal" };
        v6bad.Achievements = new List<string> { "ach_kill_1", "bad_ach", "ach_kill_1" };
        v6bad.SeenMonsters = new List<string> { "skeleton", "ghost" };
        v6bad.DropCounts = new Dictionary<string, int> { ["bad"] = -1, ["sword_short"] = 4 };
        sanitize?.Invoke(null, new object[] { v6bad });
        Check(v6bad.Difficulty == "normal" && v6bad.UnlockedDifficulties.Count == 1
              && v6bad.Achievements.Count == 1 && v6bad.SeenMonsters.Count == 1 && v6bad.SeenMonsters[0] == "skeleton"
              && !v6bad.DropCounts.ContainsKey("bad") && v6bad.DropCounts["sword_short"] == 4,
            "v6 sanitize clamps difficulty/achievements/codex/drop stats");

        // achievements: unlock, idempotency, reward granted once, progress
        var achD = SaveData.CreateNew("warrior");
        Story.Override = achD;
        achD.Gold = 0;
        Achievements.OnEvent("kill", null, 1);
        Check(Achievements.IsUnlocked("ach_kill_1") && achD.Gold == 20, "achievement unlocks on event and grants reward");
        int goldAfter = achD.Gold;
        Achievements.OnEvent("kill", null, 5);
        Check(Achievements.Unlock("ach_kill_1") == false && achD.Gold == goldAfter, "achievement unlock is idempotent (no double reward)");
        Achievements.OnEvent("kill", null, 94);
        Check(Achievements.IsUnlocked("ach_kill_100") && Achievements.Progress("ach_kill_100") == 100, "counter achievement reaches target");
        Achievements.OnValue("depth", 10);
        Check(Achievements.IsUnlocked("ach_depth_5") && Achievements.IsUnlocked("ach_depth_10") && !Achievements.IsUnlocked("ach_depth_15"), "max-value achievements unlock at thresholds");
        Achievements.OnEvent("boss_kill", "warden");
        Check(Achievements.IsUnlocked("ach_boss_warden") && !Achievements.IsUnlocked("ach_boss_butcher"), "param-filtered achievement");
        achD.Equipment["ring1"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["ember_ring"], new Rng(3));
        achD.Equipment["weapon"] = ItemGenerator.Create("sword_short", 5, ItemRarity.Rare, new Rng(4));
        Achievements.RefreshDerived();
        Check(Achievements.IsUnlocked("ach_equip_unique") && Achievements.IsUnlocked("ach_equip_rare"), "derived equip achievements");
        // set flag achievement
        var setAch = SaveData.CreateNew("warrior");
        Story.Override = setAch;
        setAch.Level = 14;
        setAch.Equipment["weapon"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["set_war_blade"], new Rng(1));
        setAch.Equipment["armor"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["set_war_plate"], new Rng(2));
        setAch.Equipment["helm"] = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["set_war_helm"], new Rng(3));
        Achievements.RefreshDerived();
        Check(Achievements.IsUnlocked("ach_set_2") && Achievements.IsUnlocked("ach_set_3"), "set bonus achievements");

        // codex unlocks: monster encountered, item obtained, skill learned, gem obtained
        var codexD = SaveData.CreateNew("warrior");
        Story.Override = codexD;
        codexD.SeenMonsters.Clear(); codexD.SeenBases.Clear(); codexD.SeenUniques.Clear(); codexD.SeenSkills.Clear(); codexD.SeenGems.Clear();
        Codex.OnMonsterEncountered("skeleton");
        Codex.OnMonsterEncountered("skeleton");
        var cb = ItemGenerator.Create("sword_long", 5, ItemRarity.Rare, new Rng(6));
        Codex.OnItemObtained(cb);
        var cu = ItemGenerator.MakeUnique(DataRegistry.UniqueMap["windwhisper"], new Rng(7));
        Codex.OnItemObtained(cu);
        Codex.OnSkillLearned("w_bash");
        Codex.OnGemObtained("ruby");
        Check(codexD.SeenMonsters.Count == 1 && codexD.SeenBases.Count == 2 && codexD.SeenUniques.Count == 1
              && codexD.SeenSkills.Count == 1 && codexD.SeenGems.Count == 1, "codex unlocks are recorded without duplicates");
        Check(Codex.IsMonsterSeen("skeleton") && !Codex.IsMonsterSeen("golem") && Codex.IsBaseSeen("sword_long")
              && Codex.IsUniqueSeen("windwhisper") && Codex.IsSkillSeen("w_bash") && Codex.IsGemSeen("ruby"),
            "codex lookup helpers");
        // codex unlocks persist through save/load
        codexD.SeenMonsters.Add("golem");
        var codexJson = System.Text.Json.JsonSerializer.Serialize(codexD, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        var codexBack = System.Text.Json.JsonSerializer.Deserialize<SaveData>(codexJson, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        Check(codexBack != null && codexBack.SeenMonsters.Contains("golem") && codexBack.SeenMonsters.Contains("skeleton")
              && codexBack.SeenBases.Contains("sword_long") && codexBack.SeenGems.Contains("ruby"),
            "codex state persists via JSON roundtrip");

        // drop encyclopedia: stats recording + consistency with real drop rules
        var dropD = SaveData.CreateNew("warrior");
        Story.Override = dropD;
        dropD.Depth = 5;
        dropD.DropCounts.Clear(); dropD.DropFirstDepth.Clear(); dropD.RarityCounts.Clear();
        DropStats.OnItemObtained(ItemGenerator.Create("sword_long", 5, ItemRarity.Rare, new Rng(8)), "test");
        DropStats.OnItemObtained(ItemGenerator.Create("sword_long", 5, ItemRarity.Rare, new Rng(9)), "test");
        DropStats.OnItemObtained(ItemGenerator.MakeUnique(DataRegistry.UniqueMap["bloodmoon"], new Rng(10)), "test");
        DropStats.OnGemObtained("ruby");
        Check(DropStats.CountOf("sword_long") == 2 && DropStats.FirstDepthOf("sword_long") == 5
              && DropStats.CountOf("unique:bloodmoon") == 1 && DropStats.CountOf("ruby") == 1
              && DropStats.RarityCount("rare") == 2 && DropStats.RarityCount("unique") == 1
              && DropStats.TotalItemsObtained() == 3, "drop stats record counts/first depth/rarity");
        float gemProbSum = 0f;
        foreach (var gp in DropStats.GemPool()) gemProbSum += gp.prob;
        Check(DropStats.GemPool().Count == DataRegistry.GemList.Count && Mathf.Abs(gemProbSum - 1f) < 0.01f,
            "gem pool probabilities sum to 1");
        Check(DropStats.BasePool(5).Count > 0 && DropStats.BasePool(5).TrueForAll(b => b.ReqLevel <= 5)
              && DropStats.UniquePool(10, "warrior").Count > 0 && DropStats.UniquePool(10, "hunter").Count > 0,
            "drop pools respect ilvl / class rules");
        var chN = DropStats.RarityChances(0f, false);
        Check(Mathf.Abs(chN.normal + chN.magic + chN.rare + chN.unique - 1f) < 0.001f, "rarity chances sum to 1");

        // drop stats persist via save/load
        var dropJson = System.Text.Json.JsonSerializer.Serialize(dropD, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        var dropBack = System.Text.Json.JsonSerializer.Deserialize<SaveData>(dropJson, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        Check(dropBack != null && dropBack.DropCounts["sword_long"] == 2 && dropBack.DropFirstDepth["sword_long"] == 5 && dropBack.RarityCounts["rare"] == 2,
            "drop stats persist via JSON roundtrip");

        // Story hooks fire achievements during real events
        var hookD = SaveData.CreateNew("warrior");
        Story.Override = hookD;
        hookD.Achievements.Clear(); hookD.AchievementProgress.Clear();
        hookD.Quests["mq1"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 1 } };
        Story.CompleteQuest("mq1");
        Check(Achievements.IsUnlocked("ach_quest_1") && Achievements.IsUnlocked("ach_main_3") == false, "quest completion fires achievement hook");
        hookD.Quests["mq2"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 1 } };
        Story.CompleteQuest("mq2");
        hookD.Quests["mq3"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 1 } };
        Story.CompleteQuest("mq3");
        Check(Achievements.IsUnlocked("ach_main_3"), "3 main quests unlock chapter achievement");
        Story.OnCraft("upgrade");
        Check(Achievements.IsUnlocked("ach_craft_1"), "craft hook fires achievement");
        Story.OnSocket("ruby");
        Story.OnSocket("ruby");
        Story.OnSocket("ruby");
        Check(Achievements.IsUnlocked("ach_socket_3"), "socket hook fires achievement");
        Story.OnShopBuy("pip");
        Story.OnShopBuy("pip");
        Story.OnShopBuy("pip");
        Check(Achievements.IsUnlocked("ach_shop_3"), "shop hook fires achievement");
        Story.OnDialogueClosed("moen");
        Check(Achievements.IsUnlocked("ach_npc_talk_1"), "npc talk hook fires achievement");
        Story.Override = null;

        // ---- runewords: data, socket order, stats, codex, achievements ----
        Check(DataRegistry.Runewords.Count == 14 && DataRegistry.RunewordMap.ContainsKey("rw_steel") && DataRegistry.RunewordMap.ContainsKey("rw_oath")
              && DataRegistry.RunewordMap.ContainsKey("rw_frost") && DataRegistry.RunewordMap.ContainsKey("rw_ember")
              && DataRegistry.RunewordMap.ContainsKey("rw_bulwark") && DataRegistry.RunewordMap.ContainsKey("rw_venom"),
            "runeword data loaded (14 runewords)");
        bool rwRefs = true;
        foreach (var rw in DataRegistry.Runewords)
        {
            if (rw.Runes == null || rw.Runes.Count < 2) rwRefs = false;
            foreach (var rid in rw.Runes ?? new List<string>()) if (!DataRegistry.GemMap.ContainsKey(rid)) rwRefs = false;
            if (rw.Slots == null || rw.Slots.Count == 0) rwRefs = false;
            if (rw.Mods == null || rw.Mods.Count == 0) rwRefs = false;
        }
        Check(rwRefs, "runeword rune ids / slots / mods valid");
        var rwTest = g.Data;
        Story.Override = rwTest;
        rwTest.Inventory.Clear(); rwTest.Gold = 5000; rwTest.Embers = 500;
        rwTest.Gems.Clear(); rwTest.Gems["rune_el"] = 1; rwTest.Gems["rune_tir"] = 1; rwTest.Gems["rune_sol"] = 1;
        rwTest.SeenRunewords.Clear(); rwTest.Achievements.Clear(); rwTest.AchievementProgress.Clear();
        rwTest.Inventory.Add(ItemGenerator.Create("sword_long", 5, ItemRarity.Magic, new Rng(21)));
        Check(Crafting.AddSocket(0, out _) && Crafting.AddSocket(0, out _) && rwTest.Inventory[0].SocketCount == 2, "runeword test: 2 sockets on magic sword");
        var rwBefore = rwTest.ComputeStatsWith(rwTest.Inventory[0]);
        Crafting.SocketGem(0, "rune_el", out _);
        Check(string.IsNullOrEmpty(rwTest.Inventory[0].RunewordId), "wrong order / incomplete runes do not form a runeword");
        Crafting.SocketGem(0, "rune_tir", out string rwMsg);
        Check(rwTest.Inventory[0].RunewordId == "rw_steel" && DataRegistry.MatchRuneword(rwTest.Inventory[0])?.Id == "rw_steel"
              && rwMsg.Contains("钢铁") && rwTest.SeenRunewords.Contains("rw_steel") && Achievements.IsUnlocked("ach_runeword_1"),
            "socketing runes in order activates runeword + achievement");
        // the "all runewords" achievement counts SeenRunewords: the last distinct runeword must be
        // recorded before the event fires, otherwise 14/14 can never be reached
        var rwAllD = SaveData.CreateNew("warrior");
        Story.Override = rwAllD;
        rwAllD.SeenRunewords.Clear(); rwAllD.Achievements.Clear(); rwAllD.AchievementProgress.Clear();
        for (int ri = 0; ri < DataRegistry.Runewords.Count; ri++)
        {
            var def = DataRegistry.Runewords[ri];
            if (!rwAllD.SeenRunewords.Contains(def.Id)) rwAllD.SeenRunewords.Add(def.Id);
            Story.OnRunewordCrafted(def.Id);
        }
        Check(Achievements.IsUnlocked("ach_runeword_all"), "crafting all 14 runewords completes the 符文之语全典 achievement");
        Story.Override = null;
        Story.Override = null;
        var rwAfter = rwTest.ComputeStatsWith(rwTest.Inventory[0]);
        Check(Mathf.Abs((rwAfter.DamagePct - rwBefore.DamagePct) - (10f + 0f)) < 0.6f || rwAfter.DamagePct > rwBefore.DamagePct + 8f,
            "runeword mods applied to item stats");
        Check(rwAfter.AttackSpeed > rwBefore.AttackSpeed + 6f, "runeword attackSpeed bonus applied");
        Check(Crafting.ClearSockets(0, out _) && string.IsNullOrEmpty(rwTest.Inventory[0].RunewordId) && rwTest.Gems["rune_el"] == 1 && rwTest.Gems["rune_tir"] == 1,
            "removing sockets clears runeword and returns runes");
        // runeword with proc special
        rwTest.Gems["rune_sol"] = 2; rwTest.Gems["rune_tir"] = 2;
        rwTest.Inventory.Clear();
        rwTest.Inventory.Add(ItemGenerator.Create("axe_hand", 6, ItemRarity.Rare, new Rng(22)));
        Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _);
        Crafting.SocketGem(0, "rune_el", out _); Crafting.SocketGem(0, "rune_sol", out _); Crafting.SocketGem(0, "rune_tir", out _);
        Check(rwTest.Inventory[0].RunewordId == "rw_oath" && rwTest.Inventory[0].Specials.Exists(sp => sp.Effect == "nova" && sp.Trigger == "onhit"),
            "3-rune runeword with proc special");
        // new runewords: frost weapon (3 runes), ember armor, bulwark shield, venom weapon
        rwTest.Gems["rune_ort"] = 3; rwTest.Gems["rune_ral"] = 4; rwTest.Gems["rune_nef"] = 4; rwTest.Gems["rune_sol"] = 4; rwTest.Gems["rune_tir"] = 4;
        rwTest.Inventory.Clear();
        rwTest.Inventory.Add(ItemGenerator.Create("sword_long", 8, ItemRarity.Rare, new Rng(24)));
        Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _);
        Crafting.SocketGem(0, "rune_ort", out _); Crafting.SocketGem(0, "rune_ral", out _); Crafting.SocketGem(0, "rune_sol", out _);
        Check(rwTest.Inventory[0].RunewordId == "rw_frost"
              && rwTest.Inventory[0].Specials.Exists(sp => sp.Effect == "nova" && sp.DamageType == "cold" && sp.Trigger == "onhit"),
            "new weapon runeword: 霜誓 (cold nova proc)");
        var frostStats = rwTest.ComputeStatsWith(rwTest.Inventory[0]);
        Check(frostStats.ColdDmgPct >= 16f && frostStats.SpellPower >= 10f, "霜誓 mods applied (cold dmg / spell power)");
        rwTest.Inventory.Clear();
        rwTest.Inventory.Add(ItemGenerator.Create("armor_leather", 8, ItemRarity.Rare, new Rng(25)));
        Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _);
        Crafting.SocketGem(0, "rune_ral", out _); Crafting.SocketGem(0, "rune_nef", out _); Crafting.SocketGem(0, "rune_ort", out _);
        Check(rwTest.Inventory[0].RunewordId == "rw_ember"
              && rwTest.Inventory[0].Specials.Exists(sp => sp.Effect == "nova" && sp.DamageType == "fire" && sp.Trigger == "onhurt"),
            "new armor runeword: 余烬 (fire nova on hurt)");
        rwTest.Inventory.Clear();
        rwTest.Inventory.Add(ItemGenerator.Create("shield_iron", 8, ItemRarity.Rare, new Rng(26)));
        Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _);
        Crafting.SocketGem(0, "rune_sol", out _); Crafting.SocketGem(0, "rune_nef", out _); Crafting.SocketGem(0, "rune_ral", out _);
        var bulStats = rwTest.ComputeStatsWith(rwTest.Inventory[0]);
        Check(rwTest.Inventory[0].RunewordId == "rw_bulwark" && bulStats.ResFire >= 8f && bulStats.PhysicalRes >= 5f,
            "new offhand runeword: 壁垒 (all-res / physical-res)");
        rwTest.Inventory.Clear();
        rwTest.Inventory.Add(ItemGenerator.Create("axe_hand", 8, ItemRarity.Rare, new Rng(27)));
        Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _); Crafting.AddSocket(0, out _);
        Crafting.SocketGem(0, "rune_ral", out _); Crafting.SocketGem(0, "rune_tir", out _); Crafting.SocketGem(0, "rune_nef", out _);
        var venStats = rwTest.ComputeStatsWith(rwTest.Inventory[0]);
        Check(rwTest.Inventory[0].RunewordId == "rw_venom" && venStats.PoisonDmgPct >= 18f && venStats.AttackSpeed >= 6f,
            "new weapon runeword: 毒牙 (poison dmg / attack speed)");
        // sanitize recomputes runeword from sockets
        var rwBad = SaveData.CreateNew("warrior");
        rwBad.Inventory.Clear();
        var rwItem = ItemGenerator.Create("sword_short", 5, ItemRarity.Magic, new Rng(23));
        rwItem.SocketCount = 2; rwItem.Socketed = new List<string> { "rune_el", "rune_sol" }; rwItem.RunewordId = "rw_steel";
        rwBad.Inventory.Add(rwItem);
        rwBad.SeenRunewords = new List<string> { "rw_steel", "bad_rw" };
        sanitize?.Invoke(null, new object[] { rwBad });
        Check(string.IsNullOrEmpty(rwBad.Inventory[0].RunewordId) && rwBad.SeenRunewords.Count == 1 && rwBad.SeenRunewords[0] == "rw_steel",
            "sanitize recomputes runeword id and cleans seen runewords");
        // codex runeword tab + gem pool 10
        ui.OpenCodex("runeword");
        Check(ui.Codex.Visible && ui.Codex.CurrentTab == "runeword", "codex runeword tab opens");
        ui.CloseAllPanels();
        rwTest.SeenRunewords.Clear(); rwTest.Gems.Clear();

        // UI panels open/close without error (achievement / codex / difficulty)
        ui.OpenAchievement();
        Check(ui.Achievement.Visible && ui.IsModalOpen, "achievement panel opens (modal)");
        ui.CloseAllPanels();
        ui.OpenCodex("drop");
        Check(ui.Codex.Visible && ui.Codex.CurrentTab == "drop" && ui.IsModalOpen, "codex drop tab opens (modal)");
        ui.CloseAllPanels();
        ui.OpenCodex("monster");
        Check(ui.Codex.Visible && ui.Codex.CurrentTab == "monster", "codex monster tab opens");
        ui.CloseAllPanels();
        ui.OpenDifficulty(false);
        Check(ui.DiffPanel.Visible && ui.IsModalOpen, "difficulty panel opens (modal)");
        // difficulty unlock state in the main-menu panel reads the active slot's save, not stale in-memory Data
        int diffSlot = g.ActiveSlot;
        var beforeDiffSave = g.PeekSlot(diffSlot);
        // controlled locked slot file on slot 2
        var prevTmpSlot = g.ActiveSlot;
        g.SelectSlot(2);
        var lockedProbe = SaveData.CreateNew("warrior");
        var jsonLocked = System.Text.Json.JsonSerializer.Serialize(lockedProbe, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        using (var wf0 = Godot.FileAccess.Open("user://save.smoke3.json", Godot.FileAccess.ModeFlags.Write)) wf0?.StoreString(jsonLocked);
        g.Data = SaveData.CreateNew("warrior");
        ui.OpenDifficulty(false);
        Check(ui.DiffPanel.Visible && !ui.DiffPanel.DebugIsUnlocked("nightmare") && ui.DiffPanel.DebugIsUnlocked("normal"),
            "menu difficulty panel shows locked state for a fresh character");
        g.NewGameDifficulty = "nightmare";
        ui.OpenDifficulty(false);
        Check(g.NewGameDifficulty == "normal" && !ui.DiffPanel.DebugIsUnlocked("nightmare"),
            "menu difficulty panel rejects a difficulty the slot has not unlocked");
        ui.DiffPanel.Close();
        // a slot save that has cleared normal unlocks nightmare in the menu panel even when Data is fresh
        var clearedSlotSave = SaveData.CreateNew("warrior");
        clearedSlotSave.UnlockedDifficulties = new List<string> { "normal", "nightmare" };
        clearedSlotSave.Difficulty = "nightmare";
        var jsonTmp = System.Text.Json.JsonSerializer.Serialize(clearedSlotSave, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        using (var wf = Godot.FileAccess.Open("user://save.smoke3.json", Godot.FileAccess.ModeFlags.Write)) wf?.StoreString(jsonTmp);
        g.Data = SaveData.CreateNew("warrior");
        ui.OpenDifficulty(false);
        Check(ui.DiffPanel.DebugIsUnlocked("nightmare") && !ui.DiffPanel.DebugIsUnlocked("hell"),
            "menu difficulty panel reflects the active slot's unlocked difficulties");
        ui.DiffPanel.Close();
        g.DeleteSlot(2);
        g.SelectSlot(prevTmpSlot);
        if (beforeDiffSave != null) g.Data = beforeDiffSave;
        g.NewGameDifficulty = "normal";
        // new character on an empty slot can only start on normal (cannot bypass the unlock chain)
        int newSlot = g.FirstEmptySlot();
        if (newSlot >= 0)
        {
            g.SelectSlot(newSlot);
            g.NewGameDifficulty = "hell";
            g.StartNewGame("warrior");
            Check(g.Data.Difficulty == "normal" && g.Data.UnlockedDifficulties.Count == 1 && g.Data.UnlockedDifficulties.Contains("normal"),
                "fresh character starts on normal even if a locked difficulty was selected");
            g.DeleteSlot(newSlot);
        }
        g.NewGameDifficulty = "normal";
        g.SelectSlot(diffSlot);
        // re-entering a run after a prestige keeps unlocked appearance themes + selected theme
        var presAppD = SaveData.CreateNew("warrior");
        presAppD.Level = 20; presAppD.Chapter = 6; presAppD.UnlockedEndless = true; presAppD.LifetimeMaxDepth = 20;
        presAppD.Appearance = "ember"; presAppD.UnlockedAppearances = new List<string> { "ember", "frost" };
        var savedDataForPrestige = g.Data;
        g.Data = presAppD;
        g.PrestigeReset();
        Check(g.Data.Prestige == 1 && g.Data.Appearance == "ember" && g.Data.UnlockedAppearances.Contains("ember")
              && g.Data.UnlockedAppearances.Contains("frost"),
            "prestige keeps unlocked appearance themes and the selected theme");
        g.Data = savedDataForPrestige;

        // restore live state for remaining regression checks
        g.Data.ClassId = "warrior"; g.Data.Difficulty = "normal"; g.Data.Chapter = 1; g.Data.Depth = 1;
        g.Data.Quests.Clear(); g.Data.StoryFlags.Clear();
        Story.Override = null;

        // descend
        g.Descend();
        Check(g.Data.Depth == 2, "descend increments depth");

        // endless-depth milestones & deep achievements
        Check(Game.EndlessMilestoneTier(15) == 0 && Game.EndlessMilestoneTier(16) == 1
              && Game.EndlessMilestoneTier(19) == 2 && Game.EndlessMilestoneTier(22) == 3
              && Game.EndlessMilestoneTier(17) == 0, "endless milestone cadence (16/19/22)");
        // milestone rewards are granted at most once per tier: rebuilding the floor must not re-award them
        g.Data.EndlessMilestones.Clear();
        g.Data.Depth = 16; g.Data.FloorSeed = 424242 + 16;
        int msGold = g.Data.Gold, msEmbers = g.Data.Embers, msSkill = g.Data.SkillPoints, msPotions = g.Data.Potions;
        g.ApplyEndlessMilestone(16);
        int afterGold = g.Data.Gold, afterEmbers = g.Data.Embers, afterSkill = g.Data.SkillPoints;
        Check(afterGold > msGold && afterEmbers > msEmbers && afterSkill == msSkill + 1
              && g.Data.EndlessMilestones.Contains(1), "endless milestone tier 1 granted once on floor 16");
        g.ApplyEndlessMilestone(16); // e.g. death retry / reload / difficulty switch rebuilding floor 16
        Check(g.Data.Gold == afterGold && g.Data.Embers == afterEmbers && g.Data.SkillPoints == afterSkill
              && g.Data.EndlessMilestones.Count == 1, "rebuilding floor 16 does not re-award the milestone");
        int msMsgBefore = ui.Hud.Messages.FindAll(m => m.Text.Contains("深渊回响")).Count;
        g.EnterFloor(16);
        Check(g.Data.EndlessMilestones.Count == 1
              && ui.Hud.Messages.FindAll(m => m.Text.Contains("深渊回响")).Count == msMsgBefore,
            "EnterFloor(16) again does not re-award the milestone");
        g.ApplyEndlessMilestone(19);
        Check(g.Data.EndlessMilestones.Contains(1) && g.Data.EndlessMilestones.Contains(2), "later milestone tiers still grant");
        g.EnterFloor(1);
        g.Data.EndlessMilestones.Clear();
        // sanitize cleans milestone tiers: invalid/duplicate entries removed, kept sorted
        var msBad = SaveData.CreateNew("warrior");
        msBad.EndlessMilestones = new List<int> { 3, 1, 3, 0, -2, 99999 };
        sanitize?.Invoke(null, new object[] { msBad });
        Check(msBad.EndlessMilestones.Count == 2 && msBad.EndlessMilestones[0] == 1 && msBad.EndlessMilestones[1] == 3,
            "sanitize cleans and sorts endless milestone tiers");
        // v6 -> v7 migration initializes the milestone list without touching existing fields
        var v6m = SaveData.CreateNew("mage");
        v6m.Version = 6; v6m.Gold = 321; v6m.Depth = 17; v6m.Chapter = 6; v6m.UnlockedEndless = true;
        v6m.Skills["fireball"] = 4;
        v6m.EndlessMilestones = null;
        migrate?.Invoke(null, new object[] { v6m });
        Check(v6m.Version == Game.SaveVersion && v6m.EndlessMilestones != null && v6m.Gold == 321
              && v6m.Depth == 17 && v6m.SkillLevel("fireball") == 4 && v6m.UnlockedEndless,
            "v6 -> v7 migration preserves fields and initializes milestones");
        Check(DataRegistry.Achievements.Exists(a => a.Id == "ach_depth_20") && DataRegistry.Achievements.Exists(a => a.Id == "ach_depth_30"),
            "endless depth achievements configured");
        Check(DataRegistry.Monsters.ContainsKey("frostknight") && DataRegistry.Monsters.ContainsKey("emberbat")
              && DataRegistry.Monsters.ContainsKey("spirit_priest")
              && DataRegistry.Uniques.Exists(u => u.Id == "glacier_aegis") && DataRegistry.Uniques.Exists(u => u.Id == "thunder_plate"),
            "deep monsters & unique gear configured");
        Check(Game.RushBossForWave(1) == "warden" && Game.RushBossForWave(3) == "overlord"
              && Game.RushBossForWave(6) == "void_herald" && Game.RushBossForWave(7) == "warden"
              && Game.RushMlvl(1) == 10 && Game.RushMlvl(3) == 16, "boss rush wave helpers & scaling");
        Check(DataRegistry.Achievements.Exists(a => a.Id == "ach_rush_5") && DataRegistry.Achievements.Exists(a => a.Id == "ach_rush_10"),
            "boss rush achievements configured");
        var rushSave = SaveData.CreateNew("warrior");
        rushSave.RushBestWave = 9999; rushSave.RushBestTime = -5f;
        sanitize?.Invoke(null, new object[] { rushSave });
        Check(rushSave.RushBestWave == 999 && rushSave.RushBestTime == 0f, "sanitize clamps boss rush records");
        Check(Mathf.Abs(Enemy.EndlessFactor(15, 0.08f) - 1f) < 0.001f && Enemy.EndlessFactor(30, 0.08f) > 2.1f
              && Enemy.EndlessFactor(30, 0.055f) > 1.8f
              && DungeonGenerator.EliteChance(1) < DungeonGenerator.EliteChance(15)
              && DungeonGenerator.EliteChance(15) < DungeonGenerator.EliteChance(30),
            "endless depth scaling & elite ramp");
        Check(DungeonGenerator.PickBoss(21) == "ash_sovereign" && DungeonGenerator.PickBoss(24) == "frost_sovereign"
              && DungeonGenerator.PickBoss(27) == "void_herald" && DungeonGenerator.PickBoss(3) == "warden"
              && DungeonGenerator.PickBoss(18) == "overlord", "endless boss rotation & classic bosses");
        Check(DataRegistry.AffixList.Count == 40 && DataRegistry.Affixes.Values.Any(a => a.Stat == "resAll")
              && DataRegistry.Affixes.Values.Any(a => a.Stat == "fireDmgPct") && DataRegistry.Affixes.Values.Any(a => a.Stat == "dodgeChance"),
            "expanded affix pool (elemental damage / pierce / dodge / all-res / absorb / gold-find)");
        var newStats = new HashSet<string> { "fireDmgPct", "coldDmgPct", "lightningDmgPct", "poisonDmgPct", "pierceChance", "dodgeChance", "resAll", "manaAbsorbPct", "stunChance", "goldFind" };
        bool rolledNew = false;
        var arng = new Rng(9871);
        for (int k = 0; k < 120; k++)
        {
            var it = ItemGenerator.Create("ring_bronze", 25, ItemRarity.Magic, arng);
            foreach (var kv in it.Mods) if (newStats.Contains(kv.Key)) rolledNew = true;
        }
        Check(rolledNew, "new affixes roll on generated magic gear");
        bool baseIconsOk = true;
        foreach (var b in DataRegistry.Bases.Values)
            if (b == null || string.IsNullOrEmpty(b.Icon) || !DataRegistry.IconIndex.ContainsKey(b.Icon)) baseIconsOk = false;
        var weaponIcons = new HashSet<string>();
        foreach (var id in new[] { "sword_short", "short_bow", "long_bow", "javelin", "war_spear", "glaive", "axe_hand", "axe_battle", "mace", "dagger", "wand", "greatsword" })
            if (DataRegistry.Bases.TryGetValue(id, out var wb)) weaponIcons.Add(wb.Icon);
        Check(baseIconsOk && weaponIcons.Count == 12 && DataRegistry.Bases["short_bow"].Icon == "bow_short"
              && DataRegistry.Bases["long_bow"].Icon == "bow_long" && DataRegistry.Bases["war_spear"].Icon == "spear",
            "weapon & gear icons distinct and mapped to atlas");
        Check(Level.EndlessBossRewardSlot("ash_sovereign") == "weapon"
              && Level.EndlessBossRewardSlot("frost_sovereign") == "armor"
              && Level.EndlessBossRewardSlot("void_herald") == "ring1"
              && ItemGenerator.RandomUniqueForSlot("weapon", 25, new Rng(7), "warrior") != null,
            "endless boss guaranteed unique reward slots");

        // ---- boss relic choice must survive the boss death dialogue ----
        // OnEnemyKilled opens the relic picker, then HandleBossStory used to call BeginAutoDialogue ->
        // CloseAllPanels and silently swallow the reward. The picker must stay open until picked,
        // and the death dialogue must only start after the pick.
        g.Data.Relics.Clear();
        g.EnterFloor(3);
        var bossLv = g.Level;
        Check(bossLv != null && bossLv.Boss != null, "depth 3 floor spawns a boss");
        if (bossLv != null && bossLv.Boss != null)
        {
            bossLv.Boss.TakeDamage(99999999f, DamageType.Physical, bossLv.Player, false, false);
            bool pickerOpen = ui.RelicChoice != null && ui.RelicChoice.Visible && ui.RelicChoice.ChoiceCount > 0;
            bool dialogueNotYet = !ui.Dialogue.Visible;
            Check(pickerOpen && dialogueNotYet, "boss kill opens relic picker and waits before the death dialogue");
            if (pickerOpen)
            {
                ui.RelicChoice.DebugChoose(0);
                Check(Relics.HeldCount(g.Data) == 1, "picking the boss relic grants it");
                Check(ui.Dialogue.Visible, "boss death dialogue starts after the relic pick");
                ui.Dialogue.Close();
            }
            ui.CloseAllPanels();
        }
        g.Data.Relics.Clear();

        // ---- pause menu difficulty switch must not leave a stale pause overlay ----
        // Rebuilding the floor unpauses the tree; the pause menu must be hidden as well.
        g.Data.Difficulty = "normal";
        g.Data.UnlockedDifficulties = new List<string> { "normal", "nightmare" };
        g.EnterFloor(2);
        ui.OpenPause();
        Check(ui.Pause.Visible && g.GetTree().Paused, "pause menu pauses the tree");
        ui.OpenDifficulty(true);
        Check(ui.DiffPanel.Visible, "difficulty panel opens from the pause menu");
        ui.DiffPanel.DebugChoose("nightmare");
        Check(g.Data.Difficulty == "nightmare" && !ui.Pause.Visible && !ui.DiffPanel.Visible && !g.GetTree().Paused,
            "switching difficulty from pause hides the pause menu and resumes the game");
        Check(g.Level != null && IsInstanceValid(g.Level) && g.Level.Depth == 2,
            "difficulty switch rebuilds the current floor");
        g.Data.Difficulty = "normal";
        g.Data.UnlockedDifficulties = new List<string> { "normal" };
        // switching difficulty is refused during Boss Rush (would replace the arena with a normal floor)
        g.StartBossRush();
        bool rushSwitch = Difficulty.SwitchTo("nightmare", rebuildFloor: true);
        Check(!rushSwitch && g.InBossRush && g.Level != null && g.Level.BossRushMode, "difficulty switch is refused during Boss Rush");
        g.EndBossRush();
        ui.CloseAllPanels();
        g.EnterFloor(1);
        g.Data.Difficulty = "normal";

        // ---- every stat key used by data files is known to StatNames / OrderedMods / FormatMod ----
        // Sanitize drops item mods whose key is missing from StatNames, and tooltips only render keys
        // listed in OrderedMods; data-driven keys like goldFind / maxHpPct used to be invisible or wiped.
        Check(ItemGenerator.StatNames.ContainsKey("goldFind") && ItemGenerator.StatNames.ContainsKey("maxHpPct")
              && ItemGenerator.StatNames.ContainsKey("maxMpPct") && ItemGenerator.StatNames.ContainsKey("moveSpeedPct")
              && ItemGenerator.StatNames.ContainsKey("mpRegenPct") && ItemGenerator.StatNames.ContainsKey("manaCostPct")
              && ItemGenerator.StatNames.ContainsKey("lifeOnKill") && ItemGenerator.StatNames.ContainsKey("potionFindPct")
              && ItemGenerator.StatNames.ContainsKey("defensePct") && ItemGenerator.StatNames.ContainsKey("projectileSlowPct"),
            "StatNames covers every stat key used by data files");
        var allDataStats = new HashSet<string> { "goldFind", "maxHpPct", "maxMpPct", "moveSpeedPct", "mpRegenPct", "manaCostPct", "lifeOnKill", "potionFindPct", "defensePct", "projectileSlowPct" };
        bool orderedCoversAll = true;
        foreach (var st in allDataStats)
        {
            var probe = new Dictionary<string, float> { [st] = 1f };
            if (ItemGenerator.OrderedMods(probe).Count != 1) orderedCoversAll = false;
            string txt = ItemGenerator.FormatMod(st, 10f);
            if (txt.Contains(st) || !txt.Contains("+")) orderedCoversAll = false;
        }
        Check(orderedCoversAll, "OrderedMods & FormatMod render every data stat key");
        // a goldFind affix on an item must survive Sanitize (it used to be silently stripped)
        var goldAffixItem = ItemGenerator.Create("ring_bronze", 8, ItemRarity.Magic, new Rng(31));
        goldAffixItem.Mods["goldFind"] = 25f;
        var goldSave = SaveData.CreateNew("warrior");
        goldSave.Inventory.Add(goldAffixItem);
        sanitize?.Invoke(null, new object[] { goldSave });
        Check(goldSave.Inventory.Count == 1 && goldSave.Inventory[0].Mods.TryGetValue("goldFind", out float gf) && Mathf.Abs(gf - 25f) < 0.01f,
            "sanitize keeps the goldFind stat on items");

        // ---- codex achievement targets match the real data counts ----
        var allMonAch = DataRegistry.Achievement("ach_codex_all_monsters");
        var codexSetAch = DataRegistry.Achievement("ach_codex_set_3");
        Check(allMonAch != null && allMonAch.Target == DataRegistry.Monsters.Count && DataRegistry.Monsters.Count == 21
              && codexSetAch != null && codexSetAch.Target == DataRegistry.Sets.Count && DataRegistry.Sets.Count == 4,
            "codex achievement targets match monster (21) and set (4) counts");
        var codexAchD = SaveData.CreateNew("warrior");
        Story.Override = codexAchD;
        foreach (var mid in DataRegistry.Monsters.Keys) Codex.OnMonsterEncountered(mid);
        Check(Achievements.IsUnlocked("ach_codex_all_monsters"), "unlocking all 21 monsters completes the codex monster achievement");
        foreach (var st in DataRegistry.Sets)
            foreach (var pieceId in st.Pieces)
                if (DataRegistry.UniqueMap.TryGetValue(pieceId, out var ud))
                    Codex.OnItemObtained(ItemGenerator.MakeUnique(ud, new Rng(3)));
        Check(Achievements.IsUnlocked("ach_codex_set_3"), "collecting all 4 sets completes the codex set achievement");
        Story.Override = null;

        // ---- Boss Rush merges codex / drop stats / relic collection back into the main save ----
        var rushMain = SaveData.CreateNew("warrior");
        rushMain.SeenMonsters.Clear(); rushMain.SeenBases.Clear(); rushMain.SeenUniques.Clear();
        rushMain.SeenGems.Clear(); rushMain.SeenRelics.Clear();
        rushMain.DropCounts.Clear(); rushMain.DropFirstDepth.Clear(); rushMain.RarityCounts.Clear();
        rushMain.RushBestWave = 0; rushMain.RushBestTime = 0f;
        g.Data = rushMain;
        g.InGame = true;
        g.StartBossRush();
        // simulate tower progress: new monster seen, gem obtained, relic collected, item drop recorded
        Codex.OnMonsterEncountered("void_herald");
        Codex.OnGemObtained("diamond");
        var rushDrop = ItemGenerator.Create("sword_long", 12, ItemRarity.Rare, new Rng(41));
        Codex.OnItemObtained(rushDrop);
        DropStats.OnItemObtained(rushDrop, "boss_rush");
        Relics.Grant(g.Data, "flame_heart");
        Check(g.Data.Relics.Count == 1 && g.Data.SeenRelics.Contains("flame_heart"), "tower run records relic collection on the snapshot");
        g.EndBossRush();
        Check(g.Data != rushMain && g.Data.SeenMonsters.Contains("void_herald") && g.Data.SeenGems.Contains("diamond")
              && g.Data.SeenBases.Contains("sword_long") && g.Data.SeenRelics.Contains("flame_heart")
              && g.Data.DropCounts.TryGetValue("sword_long", out int rdc) && rdc >= 1
              && g.Data.RarityCounts.TryGetValue("rare", out int rrc) && rrc >= 1
              && g.Data.DropFirstDepth.TryGetValue("sword_long", out int rfd) && rfd >= 1,
            "EndBossRush merges codex, drop stats and relic collection into the main save");
        Check(g.Data.Relics.Count == 0 && g.Data.RushBestWave >= 1, "EndBossRush clears held relics and keeps the wave record");
        // merging must not double-count stats already present in the main save snapshot
        int baseDropCount = g.Data.DropCounts["sword_long"];
        g.StartBossRush();
        var extraDrop = ItemGenerator.Create("sword_long", 12, ItemRarity.Rare, new Rng(42));
        Codex.OnItemObtained(extraDrop);
        DropStats.OnItemObtained(extraDrop, "boss_rush");
        g.EndBossRush();
        Check(g.Data.DropCounts["sword_long"] == baseDropCount + 1,
            "EndBossRush adds only the tower's extra drops (no double count)");
        g.Data = SaveData.CreateNew("warrior");
        g.EnterFloor(1);
        g.Data.Difficulty = "normal";
        ui.CloseAllPanels();

        // ---- real socketing path: the last distinct runeword must be recorded before the event fires ----
        // (Crafting reads Game.I.Data; drive the live save with no Story.Override)
        Story.Override = null;
        var liveRw = g.Data;
        liveRw.SeenRunewords.Clear(); liveRw.Achievements.Clear(); liveRw.AchievementProgress.Clear();
        liveRw.Inventory.Clear(); liveRw.Gold = 99999; liveRw.Embers = 9999; liveRw.Gems.Clear();
        foreach (var def in DataRegistry.Runewords)
        {
            foreach (var r in def.Runes) liveRw.Gems[r] = (liveRw.Gems.TryGetValue(r, out int c) ? c : 0) + 1;
            string baseId = def.Slots.Contains("weapon") ? "sword_long"
                : def.Slots.Contains("armor") ? "armor_chain"
                : def.Slots.Contains("helm") ? "helm_iron" : "shield_iron";
            liveRw.Inventory.Clear();
            liveRw.Inventory.Add(ItemGenerator.Create(baseId, 8, ItemRarity.Rare, new Rng(31 + def.Runes.Count)));
            for (int sIdx = 0; sIdx < def.Runes.Count; sIdx++) Crafting.AddSocket(0, out _);
            foreach (var r in def.Runes) Crafting.SocketGem(0, r, out _);
        }
        Check(liveRw.SeenRunewords.Count == DataRegistry.Runewords.Count && Achievements.IsUnlocked("ach_runeword_all"),
            "socketing every runeword through Crafting unlocks the all-runewords achievement");
        liveRw.Inventory.Clear();

        // ---- prestige keeps the story clear markers (Story.OnNewGame used to wipe them) ----
        var presClearD = SaveData.CreateNew("warrior");
        presClearD.Level = 20; presClearD.Chapter = 6; presClearD.EndingSeen = true; presClearD.UnlockedEndless = true;
        presClearD.LifetimeMaxDepth = 20;
        var savedDataForPresClear = g.Data;
        g.Data = presClearD;
        g.PrestigeReset();
        Check(g.Data.Prestige == 1 && g.Data.EndingSeen && g.Data.UnlockedEndless && g.Data.Chapter == 1,
            "prestige keeps EndingSeen / UnlockedEndless while restarting at chapter 1");
        g.Data = savedDataForPresClear;

        // ---- the ending dialogue cannot be dismissed with Esc, and is re-offered if missed ----
        var endDialogueD = SaveData.CreateNew("warrior");
        endDialogueD.Chapter = 5; endDialogueD.Depth = 15; endDialogueD.EndingSeen = false;
        endDialogueD.Quests["mq5"] = new QuestState { State = "active" };
        var savedDataForEnding = g.Data;
        g.Data = endDialogueD;
        g.EnterFloor(15);
        Story.Override = null;
        ui.BeginAutoDialogue("ending_intro_1", "moen", null, lockClose: true);
        Check(ui.Dialogue.Visible && ui.Dialogue.LockClose, "ending dialogue opens locked");
        bool escClosed = ui.Dialogue.DebugEscape();
        Check(!escClosed && ui.Dialogue.Visible, "Esc cannot dismiss the locked ending dialogue");
        // walk the whole ending dialogue (pages -> options -> ending screen)
        for (int i = 0; i < 40 && ui.Dialogue.Visible; i++)
        {
            ui.Dialogue.DebugChoose(0);
            if (!ui.Dialogue.Visible) break;
            ui.Dialogue.DebugAdvance();
        }
        Check(!ui.Dialogue.Visible && g.Data.EndingSeen && g.Data.UnlockedEndless,
            "ending dialogue can still be completed normally");
        if (ui.Ending != null) ui.HideEnding();
        ui.CloseAllPanels();
        // simulate the ending being lost (boss dead, mq5 ready, EndingSeen still false) -> re-offered on floor 15
        endDialogueD.EndingSeen = false;
        endDialogueD.Quests["mq5"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 1 } };
        g.EnterFloor(15);
        bool resumed = g.TryResumeEnding();
        Check(resumed && ui.Dialogue.Visible && ui.Dialogue.LockClose, "lost ending dialogue is re-offered on floor 15");
        ui.Dialogue.Close();
        ui.CloseAllPanels();
        g.Data = savedDataForEnding;
        g.EnterFloor(1);
        ui.CloseAllPanels();

        // ---- endless boss reward drops at the boss position, not at the map origin ----
        var bossRewardD = SaveData.CreateNew("warrior");
        g.Data = bossRewardD;
        g.EnterFloor(21);
        var rewardLv = g.Level;
        Check(rewardLv != null && rewardLv.Boss != null && rewardLv.Boss.IsBoss, "depth 21 spawns an endless sovereign");
        if (rewardLv != null && rewardLv.Boss != null)
        {
            for (int k = 0; k < SaveData.InventorySize; k++) bossRewardD.Inventory.Add(ItemGenerator.Create("sword_short", 1, ItemRarity.Normal, new Rng(5 + k)));
            int pickupsBefore = rewardLv.Pickups.Count;
            Vector2 bossPos = rewardLv.Boss.Position;
            rewardLv.Boss.TakeDamage(99999999f, DamageType.Physical, rewardLv.Player, false, false);
            Pickup rewardPickup = null;
            for (int i = 0; i < rewardLv.Pickups.Count; i++)
                if (rewardLv.Pickups[i] != null && rewardLv.Pickups[i].Type == Pickup.Kind.Item) rewardPickup = rewardLv.Pickups[i];
            Check(rewardLv.Pickups.Count > pickupsBefore && rewardPickup != null
                  && rewardPickup.Position.DistanceTo(bossPos) < 120f,
                "endless boss unique drops near the boss (not at map origin)");
        }
        ui.CloseAllPanels();
        g.Data = savedDataForEnding;
        g.EnterFloor(1);
        ui.CloseAllPanels();

        // ---- higher-difficulty final boss clears must fire difficulty_clear even after the ending played ----
        var diffClearD = SaveData.CreateNew("warrior");
        diffClearD.Difficulty = "normal";
        diffClearD.UnlockedDifficulties = new List<string> { "normal" };
        diffClearD.EndingSeen = true; diffClearD.UnlockedEndless = true; diffClearD.Chapter = 6;
        diffClearD.Quests["mq5"] = new QuestState { State = "done" };
        Story.Override = diffClearD;
        diffClearD.Difficulty = "nightmare";
        Story.OnFinalBossCleared();
        Check(diffClearD.UnlockedDifficulties.Contains("hell")
              && Achievements.IsUnlocked("ach_diff_nightmare"),
            "clearing depth 15 on nightmare unlocks hell and fires the difficulty achievement");
        Story.Override = null;

        // ---- block chance comparison honours the offhand override ----
        var blockD = SaveData.CreateNew("warrior");
        var woodShield = ItemGenerator.Create("shield_wood", 3, ItemRarity.Normal, new Rng(61));
        var ironShield = ItemGenerator.Create("shield_iron", 7, ItemRarity.Normal, new Rng(62));
        blockD.Equipment["offhand"] = woodShield;
        var blockBase = blockD.ComputeStats();
        var blockNext = blockD.ComputeStatsWith(ironShield);
        Check(blockBase.BlockChance > 0f && blockNext.BlockChance > blockBase.BlockChance + 5f,
            "block chance comparison reflects the offhand override (shield upgrade visible)");

        // ---- prestige confirmation disarms when the character panel is closed ----
        var presArmD = SaveData.CreateNew("warrior");
        presArmD.Level = 20; presArmD.Chapter = 6; presArmD.UnlockedEndless = true; presArmD.LifetimeMaxDepth = 20;
        var savedDataForPresArm = g.Data;
        g.Data = presArmD;
        ui.Character.Visible = true;
        ui.Character.DebugPressPrestige();
        Check(ui.Character.PrestigeArmed && g.Data.Prestige == 0, "first prestige press only arms the confirmation");
        ui.Character.Visible = false;
        ui.Character._Process(0.016); // closed panels process one frame before hiding state
        Check(!ui.Character.PrestigeArmed, "closing the character panel disarms the prestige confirmation");
        g.Data = savedDataForPresArm;
        ui.CloseAllPanels();

        // ---- ring1/ring2 equip slots resolve to the base slot "ring" for unique lookups ----
        Check(ItemGenerator.UniquesForSlot("ring1", 25, "warrior").Count >= 4
              && ItemGenerator.UniquesForSlot("ring2", 25, "warrior").Count >= 4
              && ItemGenerator.RandomUniqueForSlot("ring1", 25, new Rng(13), "warrior") != null
              && ItemGenerator.RandomUniqueForSlot("ring1", 25, new Rng(13), "warrior").Slot == "ring",
            "ring1/ring2 slots resolve to ring uniques (endless void_herald ring reward works)");
        Check(ItemGenerator.UniquesForSlot("ring", 25, "warrior").Count == ItemGenerator.UniquesForSlot("ring1", 25, "warrior").Count,
            "ring1 lookup matches the canonical ring lookup");

        // ---- rebinding a skill must release its previous key ----
        GameSettings.ResetSkillKeys(false);
        var hotA = DataRegistry.ActiveSkills("warrior")[0];
        string oldKeyA = GameSettings.SkillKey(hotA);
        string newKeyA = oldKeyA == "F1" ? "F2" : "F1";
        int hotIdxA = DataRegistry.SkillIndexMap[hotA.Id];
        GameSettings.BindSkillKey("warrior", hotA.Id, newKeyA, false);
        Check(DataRegistry.ActiveIndexForKey("warrior", newKeyA) == hotIdxA,
            "rebound skill casts on its new key");
        Check(DataRegistry.ActiveIndexForKey("warrior", oldKeyA) != hotIdxA,
            "rebound skill no longer casts on its old key");
        GameSettings.ResetSkillKeys(false);
        Check(DataRegistry.ActiveIndexForKey("warrior", oldKeyA) == hotIdxA,
            "resetting hotkeys restores the default key");

        // ---- chapter achievement unlocks immediately when a mainline quest advances the chapter ----
        var chapAchD = SaveData.CreateNew("warrior");
        Story.Override = chapAchD;
        chapAchD.Chapter = 2;
        chapAchD.Quests["mq2"] = new QuestState { State = "active", Progress = new Dictionary<string, int> { ["0"] = 1 } };
        Story.CompleteQuest("mq2");
        Check(chapAchD.Chapter == 3 && Achievements.IsUnlocked("ach_chapter_3"),
            "completing mq2 reaches chapter 3 and unlocks the chapter-3 achievement immediately");
        Story.Override = null;

        // ---- drop encyclopedia matches the real drop rules ----
        var poolAll = DropStats.BasePool(40);
        Check(poolAll.Count == DataRegistry.BaseList.Count - 1 && !poolAll.Exists(b => b.Slot == "charm"),
            "drop encyclopedia base pool excludes charm bases (RandomBase never rolls them)");
        var greedModDef = DataRegistry.Modifier("greed");
        float chancePlain = DropStats.ItemDropChance(false, false, 0f, 4);
        float chanceGreed = DropStats.ItemDropChance(false, false, 0f, 4, greedModDef);
        Check(greedModDef != null && Mathf.Abs(chanceGreed - chancePlain * (1f + greedModDef.DropBonusPct / 100f)) < 0.0001f,
            "drop chance helper includes the floor modifier drop bonus");
        bool variantTintsOk = true;
        foreach (var m in DataRegistry.Monsters.Values)
            if (m != null && !m.Boss && m.Id != m.Sprite && string.IsNullOrEmpty(m.Tint)) variantTintsOk = false;
        Check(variantTintsOk, "every re-skinned monster variant has its own tint (霜语者 / 雷蝠 etc.)");

        // ---- full-inventory reward drops on the ground are counted on pickup, not twice ----
        var rewardDropD = SaveData.CreateNew("warrior");
        g.Data = rewardDropD;
        g.InGame = true;
        g.EnterFloor(1);
        for (int k = 0; k < SaveData.InventorySize; k++)
            rewardDropD.Inventory.Add(ItemGenerator.Create("sword_short", 1, ItemRarity.Normal, new Rng(200 + k)));
        rewardDropD.DropCounts.Clear(); rewardDropD.RarityCounts.Clear(); rewardDropD.DropFirstDepth.Clear();
        var giftItem = ItemGenerator.Create("ring_bronze", 3, ItemRarity.Rare, new Rng(88));
        Story.GiveItem(giftItem);
        var giftPickup = g.Level?.Pickups.Find(pp => pp != null && pp.Item == giftItem);
        Check(giftPickup != null && DropStats.CountOf("ring_bronze") == 0 && DropStats.TotalItemsObtained() == 0,
            "a full-inventory reward dropped on the ground is not counted before pickup");
        rewardDropD.Inventory.RemoveAt(0);
        giftPickup?.Collect();
        Check(rewardDropD.Inventory.Contains(giftItem) && DropStats.CountOf("ring_bronze") == 1 && DropStats.RarityCount("rare") == 1,
            "picking up the dropped reward records its drop stats exactly once");

        // ---- returning to the menu clears held relics BEFORE saving ----
        var relicMenuD = SaveData.CreateNew("warrior");
        g.Data = relicMenuD;
        g.InGame = true;
        g.EnterFloor(1);
        Relics.Grant(g.Data, "flame_heart");
        g.BackToMenu(true);
        var relicReload = g.Load();
        Check(Relics.HeldCount(g.Data) == 0 && relicReload != null && Relics.HeldCount(relicReload) == 0,
            "BackToMenu clears held relics before saving so continuing does not restore them");
        g.InGame = true;
        ui.HideMenu();

        // ---- tower end clears relics held in the restored main snapshot too ----
        var rushRelicD = SaveData.CreateNew("warrior");
        Relics.Grant(rushRelicD, "iron_heart");
        g.Data = rushRelicD;
        g.InGame = true;
        g.StartBossRush();
        g.EndBossRush();
        var rushRelicReload = g.Load();
        Check(Relics.HeldCount(g.Data) == 0 && rushRelicReload != null && Relics.HeldCount(rushRelicReload) == 0,
            "EndBossRush clears held relics from the restored save before persisting it");

        // ---- prestige unlocks its achievement BEFORE the reset save ----
        var presPersistD = SaveData.CreateNew("warrior");
        presPersistD.Level = 20; presPersistD.Chapter = 6; presPersistD.EndingSeen = true;
        presPersistD.UnlockedEndless = true; presPersistD.LifetimeMaxDepth = 20;
        g.Data = presPersistD;
        g.InGame = true;
        g.PrestigeReset();
        var presReload = g.Load();
        Check(g.Data.Prestige == 1 && presReload != null && presReload.Prestige == 1 && presReload.Achievements.Contains("ach_prestige_1"),
            "prestige achievement is unlocked before the reset save (persisted on reload)");

        // ---- floor modifier gold/magic find actually feeds the kill drop stats ----
        int goldNoMod = -1, goldGreed = -1;
        for (int pass = 0; pass < 2; pass++)
        {
            g.Data = SaveData.CreateNew("warrior");
            g.InGame = true;
            g.EnterFloor(2);
            var dropLv = g.Level;
            dropLv.ModifierId = pass == 0 ? "" : "greed";
            dropLv.Player.RecalcStats(false);
            var victim = dropLv.SpawnEnemy("skeleton", dropLv.Player.Position + new Vector2(26, 0));
            victim.Mlvl = 4;
            dropLv.Rng = new Rng(777);
            // Open-world levels are persistent: ignore gold pickups left by earlier tests / passes.
            var priorPickups = new HashSet<Pickup>(dropLv.Pickups);
            dropLv.OnEnemyKilled(victim);
            int goldAmt = 0;
            foreach (var pk in dropLv.Pickups)
                if (!priorPickups.Contains(pk) && IsInstanceValid(pk) && pk.Type == Pickup.Kind.Gold) { goldAmt = pk.GoldAmount; break; }
            if (pass == 0) goldNoMod = goldAmt; else goldGreed = goldAmt;
        }
        Check(goldNoMod > 0 && goldGreed > goldNoMod,
            "floor modifier gold-find applies to kill gold drops (greed)");

        // ---- weapon-scaled projectiles carry the crushing blow chance ----
        g.Data = SaveData.CreateNew("warrior");
        g.Data.Level = 10;
        var cbWeapon = ItemGenerator.Create("sword_long", 8, ItemRarity.Rare, new Rng(71));
        cbWeapon.Mods["crushingBlow"] = 25f;
        g.Data.Equipment["weapon"] = cbWeapon;
        g.EnterFloor(2);
        var projLv = g.Level;
        var projPlayer = projLv?.Player;
        if (projLv != null && projPlayer != null)
        {
            projPlayer.RecalcStats(full: true);
            Check(projPlayer.Stats.CrushingBlow >= 24.9f, "crushing blow gear raises the stat (test precondition)");
            var multDef = DataRegistry.SkillMap["h_multiple_shot"];
            projLv.Projectiles.Clear();
            projPlayer.RunSkillEffectForTest(multDef, 1, projPlayer.Position + Vector2.Right * 120f);
            var spawned = projLv.Projectiles.FindAll(pp => IsInstanceValid(pp));
            Check(spawned.Count > 0 && spawned.TrueForAll(pp => Mathf.Abs(pp.CrushingChance - projPlayer.Stats.CrushingBlow) < 0.01f && pp.CrushingChance >= 24.9f),
                "weapon-scaled projectiles carry the crushing blow chance");
            projLv.Projectiles.Clear();
            projPlayer.RunSkillEffectForTest(DataRegistry.SkillMap["m_fire_bolt"], 1, projPlayer.Position + Vector2.Right * 120f);
            var fireBolt = projLv.Projectiles.Find(pp => IsInstanceValid(pp));
            Check(fireBolt != null && Mathf.Abs(fireBolt.CrushingChance) < 0.01f,
                "spell projectiles do not carry crushing blow");
            projPlayer.ResetCastStateForTest();
            projLv.Projectiles.Clear();
        }
        ui.CloseAllPanels();

        // ---- OPEN WORLD: one continuous persistent map, region streaming, boss gates ----
        g.ShowMenu(); // start a fresh world with a fixed seed
        g.InGame = true;
        var worldD = SaveData.CreateNew("warrior");
        worldD.FloorSeed = 424242;
        g.Data = worldD;
        g.EnterFloor(1);
        var wlv = g.Level;
        var world = wlv?.Map;
        Check(world != null && world.Regions.Count >= 2 && wlv.ActiveRegionCount > 0 && wlv.ActiveRegionCount <= 4,
            "open world builds one continuous map with bounded region streaming");
        if (world != null)
        {
            world.EnsureThrough(21);
            wlv.SyncDirtyTiles();
            // boss gate seals the passage until the boss falls
            bool gateLocked = world.IsExitLocked(3);
            var gate3 = world.Region(3).ExitGateCell.Value;
            bool sealedTile = world.Tiles[gate3.X, gate3.Y] == 2;
            world.MarkBossDefeated(3);
            bool openedTile = world.Tiles[gate3.X, gate3.Y] == 1 && !world.IsExitLocked(3);
            Check(gateLocked && sealedTile && openedTile, "boss gate seals the crossing until the boss is defeated");
            for (int d = 6; d <= 18; d += 3) world.MarkBossDefeated(d);
            bool adjacent = true, connected = true;
            for (int d = 1; d <= 20; d++)
            {
                var (c1, r1) = WorldMap.GridOf(d);
                var (c2, r2) = WorldMap.GridOf(d + 1);
                if (Math.Abs(c1 - c2) + Math.Abs(r1 - r2) != 1) adjacent = false;
                var a = world.Region(d);
                var b = world.Region(d + 1);
                if (wlv.FindPath(world.CellCenter(a.LocalToWorld(a.Local.StartCell)),
                                 world.CellCenter(b.LocalToWorld(b.Local.StartCell)), 8f).Count == 0)
                    connected = false;
            }
            Check(adjacent && connected, "consecutive regions are adjacent and reachable by walking");

            // walking across a region border updates depth in place (no level reload)
            var wr2 = world.Region(2);
            Vector2 pos2 = world.CellCenter(wr2.LocalToWorld(wr2.Local.StartCell));
            wlv.Player.Position = pos2;
            wlv.UpdateWorldRegions();
            Check(ReferenceEquals(g.Level, wlv) && wlv.Depth == 2 && worldD.Depth == 2 && worldD.MaxDepth >= 2
                  && wlv.ActiveRegionCount <= 4,
                "crossing into region 2 updates depth in place without reloading the level");
            // backtracking is free and preserves deepest record / consumed state
            var regSave2 = world.RegionSave(2);
            regSave2.MarkDead(0);
            regSave2.ChestOpened = true;
            regSave2.CampfireRested = true;
            var wr1 = world.Region(1);
            wlv.Player.Position = world.CellCenter(wr1.LocalToWorld(wr1.Local.StartCell));
            wlv.UpdateWorldRegions();
            int maxBefore = worldD.MaxDepth;
            Check(ReferenceEquals(g.Level, wlv) && wlv.Depth == 1 && worldD.Depth == 1 && worldD.MaxDepth == maxBefore
                  && regSave2.IsDead(0) && regSave2.ChestOpened,
                "backtracking keeps deepest record and per-region consumed state");
            // saved world position & region states survive a save/load roundtrip
            Vector2 savedWorldPos = world.CellCenter(wr2.LocalToWorld(wr2.Local.StartCell)) + new Vector2(4, 2);
            wlv.Player.Position = savedWorldPos;
            worldD.Depth = 2;
            worldD.WorldX = savedWorldPos.X;
            worldD.WorldY = savedWorldPos.Y;
            g.Save();
            var loadedWorld = g.Load();
            Check(loadedWorld.Version == Game.SaveVersion && loadedWorld.RegionStates.TryGetValue(2, out var rs2)
                  && rs2.IsDead(0) && rs2.ChestOpened && rs2.CampfireRested
                  && Mathf.Abs(loadedWorld.WorldX - savedWorldPos.X) < 0.01f,
                "v8 save persists hero world position and per-region state");
            g.ShowMenu();
            g.ContinueGame();
            Check(g.Level != null && g.Level.Depth == 2
                  && g.Level.Player.Position.DistanceTo(savedWorldPos) < 1f,
                "ContinueGame restores the hero at the saved world position");
            // consumed campfire/chest are not respawned on re-entry
            g.Level.Player.Position = savedWorldPos;
            g.Level.UpdateWorldRegions();
            Check(g.Level.Campfire == null && !g.Level.Chests.Exists(c => c.RegionDepth == 2),
                "rested campfire and opened chest stay consumed when revisiting a region");
            // world map overview panel
            ui.WorldMap.Open();
            Check(ui.WorldMap.Visible && ui.IsModalOpen, "world map overview opens with M");
            ui.CloseAllPanels();
            // endless regions are part of the same world
            var r21 = world.Region(21);
            Check(r21 != null && wlv.FindPath(world.CellCenter(world.Region(20).LocalToWorld(world.Region(20).Local.StartCell)),
                                             world.CellCenter(r21.LocalToWorld(r21.Local.StartCell)), 8f).Count > 0,
                "endless regions extend the same contiguous world");

            // death retry revives in place and resets only the current region
            var retryD = SaveData.CreateNew("warrior");
            retryD.FloorSeed = 12345;
            g.Data = retryD;
            g.EnterFloor(2);
            var rlv = g.Level;
            rlv.Map.RegionSave(1).MarkDead(2);
            rlv.Map.RegionSave(2).MarkDead(0);
            rlv.Player.TakeDamage(999999f, DamageType.Physical, 2);
            g.RetryFloor();
            Check(rlv == g.Level && rlv.Player != null && !rlv.Player.Dead
                  && !rlv.Map.RegionSave(2).IsDead(0) && rlv.Map.RegionSave(1).IsDead(2),
                "death retry revives in the same world and resets only the current region");
        }

        // ---- perimeter: environment modifiers are per-region (enemies and hero on entry) ----
        var envModD = SaveData.CreateNew("warrior");
        envModD.FloorSeed = 555111;
        g.ShowMenu();
        g.InGame = true;
        g.Data = envModD;
        g.EnterFloor(1);
        var envLv = g.Level;
        var envMap = envLv?.Map;
        if (envMap != null && envLv.Player != null)
        {
            envMap.EnsureThrough(3);
            envLv.SyncDirtyTiles();
            envMap.Region(2).Local.ModifierId = "greed";   // monster hp x1.2, monster drop/gold bonus
            envMap.Region(3).Local.ModifierId = "frenzy";  // monster xp x1.25, armor x0.9, speed x1.12
            var skelDef = DataRegistry.Monsters["skeleton"];
            var envE2 = new Enemy { Level = envLv };
            envE2.Init(skelDef, 2, false, new Rng(1));
            var envE3 = new Enemy { Level = envLv };
            envE3.Init(skelDef, 3, false, new Rng(2));
            int expectedEnvHp = Mathf.RoundToInt(skelDef.Hp * (1f + 0.25f * 1f) * 1.2f);
            int expectedEnvXp = Mathf.RoundToInt(skelDef.Xp * (1f + 0.28f * 2f) * 1.25f);
            Check(envE2.MaxHp == expectedEnvHp
                  && envE3.XpValue == expectedEnvXp
                  && envE3.SpeedForTest > skelDef.Speed * 1.1f && envE2.SpeedForTest <= skelDef.Speed * 1.05f,
                "region monsters use their own region's environment modifier (not the active region's)");
            envE2.Free();
            envE3.Free();
            envMap.Region(2).Local.ModifierId = "winter"; // player: cold dmg +25%, move speed -8%
            var envR2 = envMap.Region(2);
            envLv.Player.Position = envMap.CellCenter(envR2.LocalToWorld(envR2.Local.StartCell));
            envLv.UpdateWorldRegions();
            Check(envLv.ModifierId == "winter"
                  && Mathf.Abs(envLv.Player.Stats.ColdDmgPct - 25f) < 0.1f
                  && envLv.Player.Stats.MoveSpeed > 91f && envLv.Player.Stats.MoveSpeed < 93f,
                "crossing into a region immediately applies its environment modifier to the hero");
        }

        // ---- difficulty switch resets open-world state and respawns the gate boss ----
        var diffWorldD = SaveData.CreateNew("warrior");
        diffWorldD.FloorSeed = 24680;
        diffWorldD.Difficulty = "normal";
        diffWorldD.UnlockedDifficulties = new List<string> { "normal", "nightmare" };
        diffWorldD.EndingSeen = true; diffWorldD.UnlockedEndless = true; diffWorldD.Chapter = 6;
        diffWorldD.Depth = 15; diffWorldD.MaxDepth = 15;
        g.ShowMenu();
        g.InGame = true;
        g.Data = diffWorldD;
        g.EnterFloor(15);
        var diffLv = g.Level;
        var diffMap = diffLv?.Map;
        if (diffMap != null && diffLv.Player != null)
        {
            diffMap.RegionSave(15).ChestOpened = true;
            diffMap.MarkBossDefeated(15);
            var gate15 = diffMap.Region(15).ExitGateCell.Value;
            bool gateWasOpen = diffMap.Tiles[gate15.X, gate15.Y] == 1 && !diffMap.IsExitLocked(15);
            bool switched = Difficulty.SwitchTo("nightmare", true);
            Check(switched && g.Data.Difficulty == "nightmare" && gateWasOpen,
                "difficulty switch to nightmare succeeds on a cleared save");
            Check(!diffMap.IsBossDefeated(15) && diffMap.IsExitLocked(15) && diffMap.Tiles[gate15.X, gate15.Y] == 2
                  && !diffMap.RegionSave(15).ChestOpened,
                "difficulty switch clears consumed region state and reseals boss gates");
            Check(g.Level == diffLv && g.Level.Depth == 15 && g.Level.Boss != null && IsInstanceValid(g.Level.Boss)
                  && !g.Level.Boss.Dead && g.Level.Boss.IsBoss && g.Level.Boss.RegionDepth == 15,
                "depth-15 gate boss respawns after switching difficulty");
            int expectedBossHp = Mathf.RoundToInt(DataRegistry.Monsters["warden"].Hp * (1f + 0.25f * 14f) * 1.8f * 1.4f
                * (DataRegistry.Modifier(diffMap.Region(15).Local.ModifierId)?.MonsterHpMul ?? 1f));
            Check(g.Level.Boss != null && Mathf.Abs(g.Level.Boss.MaxHp - expectedBossHp) <= 3f,
                "respawned boss is scaled for the new difficulty");
        }

        // ---- prestige rebuilds a fresh open-world level (new seed, fresh hero stats) ----
        var prestWorldD = SaveData.CreateNew("warrior");
        prestWorldD.FloorSeed = 99991;
        prestWorldD.Level = 20; prestWorldD.Chapter = 6; prestWorldD.EndingSeen = true;
        prestWorldD.UnlockedEndless = true; prestWorldD.LifetimeMaxDepth = 20; prestWorldD.MaxDepth = 20;
        g.ShowMenu();
        g.InGame = true;
        g.Data = prestWorldD;
        g.EnterFloor(1);
        var oldPrestLv = g.Level;
        g.PrestigeReset();
        Check(g.Level != null && !ReferenceEquals(g.Level, oldPrestLv)
              && g.Level.Map != null && g.Level.Map.Seed == g.Data.FloorSeed
              && g.Level.Player != null && Mathf.Abs(g.Level.Player.MaxHp - g.Data.ComputeStats().MaxHp) < 1f
              && g.Level.Depth == 1,
            "prestige rebuilds a fresh world level with the new seed and level-1 hero stats");

        // ---- v7 -> v8 migration opens boss gates behind the old save's depth ----
        var legacyV7 = SaveData.CreateNew("warrior");
        legacyV7.Version = 7;
        legacyV7.Depth = 10; legacyV7.MaxDepth = 10;
        legacyV7.WorldX = 100f; legacyV7.WorldY = 200f;
        legacyV7.RegionStates.Clear();
        migrate?.Invoke(null, new object[] { legacyV7 });
        Check(legacyV7.Version == Game.SaveVersion && legacyV7.WorldX == 0f && legacyV7.WorldY == 0f
              && legacyV7.RegionStates.TryGetValue(3, out var mig3) && mig3.BossDefeated
              && legacyV7.RegionStates.TryGetValue(6, out var mig6) && mig6.BossDefeated
              && legacyV7.RegionStates.TryGetValue(9, out var mig9) && mig9.BossDefeated
              && !legacyV7.RegionStates.ContainsKey(12),
            "v7 -> v8 migration marks boss gates behind the old save depth as cleared");

        // ---- a region marked BossDefeated does not respawn its boss even without dead-spawn entries ----
        var migWorldD = SaveData.CreateNew("warrior");
        migWorldD.FloorSeed = 777333;
        migWorldD.RegionStates[3] = new WorldRegionSave { BossDefeated = true };
        g.ShowMenu();
        g.InGame = true;
        g.Data = migWorldD;
        g.EnterFloor(3);
        var migLv = g.Level;
        Check(migLv != null && migLv.Map != null && migLv.Map.Region(3) != null
              && !migLv.Enemies.Exists(e => IsInstanceValid(e) && !e.Dead && e.IsBoss && e.RegionDepth == 3)
              && !migLv.Map.IsExitLocked(3),
            "a region marked BossDefeated skips boss spawn and keeps its exit gate unlocked");

        // ---- dynamic spawns are region-tagged, unloaded with their region, and Boss is current-region only ----
        var streamD = SaveData.CreateNew("warrior");
        streamD.FloorSeed = 424243;
        g.ShowMenu();
        g.InGame = true;
        g.Data = streamD;
        g.EnterFloor(1);
        var streamLv = g.Level;
        if (streamLv != null && streamLv.Map != null && streamLv.Player != null)
        {
            var dyn = streamLv.SpawnEnemy("skeleton", streamLv.Player.Position + new Vector2(24, 0));
            Check(dyn.RegionDepth == 1 && dyn.SpawnIndex == -1,
                "dynamically spawned enemies inherit the active region depth");
            streamLv.Map.EnsureThrough(6);
            var r4 = streamLv.Map.Region(4);
            streamLv.Player.Position = streamLv.Map.CellCenter(r4.LocalToWorld(r4.Local.StartCell));
            streamLv.UpdateWorldRegions();
            Check(!streamLv.Enemies.Contains(dyn),
                "dynamic spawns in an unloaded region are removed from the active enemy list");
            Check(streamLv.Depth == 4 && streamLv.Boss == null,
                "Level.Boss only tracks the current region's boss (neighbour bosses ignored)");
        }

        // ---- sealed boss gates cannot be bypassed by teleport / leap; Boss Rush arena is sealed ----
        var gateD = SaveData.CreateNew("warrior");
        gateD.FloorSeed = 335577;
        g.ShowMenu();
        g.InGame = true;
        g.Data = gateD;
        g.EnterFloor(3);
        var gateLv = g.Level;
        if (gateLv != null && gateLv.Map != null && gateLv.Player != null)
        {
            var gmap = gateLv.Map;
            gmap.EnsureThrough(4);
            gateLv.SyncDirtyTiles();
            var gateCell3 = gmap.Region(3).ExitGateCell.Value;
            var gatePos3 = gmap.CellCenter(gateCell3);
            Vector2 approach = new Vector2(gatePos3.X - Level.Tile - 4f, gatePos3.Y);
            gateLv.Player.Position = approach;
            Vector2 farSide = gmap.CellCenter(new Vector2I(gateCell3.X + 3, gateCell3.Y));
            Check(gmap.IsExitLocked(3) && gmap.DepthAtWorld(approach) == 3
                  && gmap.DepthAtWorld(approach + Vector2.Right * 150f) == 4
                  && gateLv.FindPath(approach, farSide, 8f).Count == 0,
                "precondition: sealed gate 3/4 blocks walking with floor on the far side");
            var tpSkill = DataRegistry.SkillMap["m_teleport"];
            gateLv.Player.RunSkillEffectForTest(tpSkill, 1, approach + Vector2.Right * 150f);
            bool tpStayed = gmap.DepthAtWorld(gateLv.Player.Position) == 3;
            gateLv.Player.ResetCastStateForTest();
            gateLv.Player.Position = approach;
            var leapSkill = DataRegistry.SkillMap["w_leap"];
            gateLv.Player.RunSkillEffectForTest(leapSkill, 1, approach + Vector2.Right * 150f);
            bool leapStayed = gmap.DepthAtWorld(gateLv.Player.Position) == 3;
            Check(tpStayed && leapStayed, "teleport and leap cannot bypass a sealed boss gate");
            gmap.MarkBossDefeated(3);
            Check(!gmap.IsExitLocked(3) && gateLv.FindPath(approach, farSide, 8f).Count > 0,
                "defeating the boss opens a walkable path through the gate");
        }
        g.Data = SaveData.CreateNew("warrior");
        g.Data.FloorSeed = 335577;
        g.InGame = true;
        g.StartBossRush();
        var rushLv = g.Level;
        if (rushLv != null && rushLv.Map != null && rushLv.Player != null)
        {
            var rmap = rushLv.Map;
            var r2 = rmap.Region(2);
            bool r2StartReachable = r2 != null && rushLv.FindPath(rushLv.Player.Position,
                rmap.CellCenter(r2.LocalToWorld(r2.Local.StartCell)), 8f).Count > 0;
            Check(rushLv.BossRushMode && rmap.IsExitLocked(2) && !r2StartReachable
                  && rushLv.IsTransitionSealed(rushLv.Player.Position,
                      rmap.CellCenter(r2.LocalToWorld(r2.Local.StartCell))),
                "Boss Rush arena is sealed off from the dummy world regions");
        }
        g.EndBossRush();
        ui.CloseAllPanels();

        // ---- entering from saved world coordinates reconciles data depth/max-depth records ----
        int mismatchSeed = 313131;
        var probeWorld = new WorldMap(mismatchSeed);
        var probeR5 = probeWorld.EnsureRegion(5);
        Vector2 probePos5 = probeWorld.CellCenter(probeR5.LocalToWorld(probeR5.Local.StartCell));
        var mismatchD = SaveData.CreateNew("warrior");
        mismatchD.FloorSeed = mismatchSeed;
        mismatchD.Depth = 1; mismatchD.MaxDepth = 1; mismatchD.LifetimeMaxDepth = 1;
        mismatchD.WorldX = probePos5.X; mismatchD.WorldY = probePos5.Y;
        g.ShowMenu();
        g.InGame = true;
        g.Data = mismatchD;
        g.EnterFloor(1);
        Check(g.Level != null && g.Level.Depth == 5 && g.Data.Depth == 5
              && g.Data.MaxDepth >= 5 && g.Data.LifetimeMaxDepth >= 5,
            "entering from saved world coordinates reconciles data depth/max-depth with the actual region");

        // ---- sanitize clamps v8 world fields and repairs RegionStates ----
        var corruptD = SaveData.CreateNew("warrior");
        corruptD.Depth = 999; corruptD.MaxDepth = 999; corruptD.LifetimeMaxDepth = 999;
        corruptD.RegionStates = new Dictionary<int, WorldRegionSave>
        {
            [0] = new WorldRegionSave { BossDefeated = true },
            [49] = new WorldRegionSave { BossDefeated = true },
            [3] = new WorldRegionSave { BossDefeated = true, DeadSpawns = new List<int> { -1, 3, 257, 3, 0 } },
            [4] = null,
        };
        corruptD.WorldX = float.NaN;
        corruptD.WorldY = 1e9f;
        sanitize?.Invoke(null, new object[] { corruptD });
        Check(corruptD.Depth == 48 && corruptD.MaxDepth == 48 && corruptD.LifetimeMaxDepth == 48
              && corruptD.RegionStates.Count == 1 && corruptD.RegionStates.ContainsKey(3)
              && corruptD.RegionStates[3].DeadSpawns.Count == 2
              && corruptD.RegionStates[3].DeadSpawns.Contains(3) && corruptD.RegionStates[3].DeadSpawns.Contains(0)
              && corruptD.WorldX == 0f && corruptD.WorldY > 0f
              && corruptD.WorldY <= WorldMap.Rows * WorldMap.RegionSize * Level.Tile - 1f,
            "sanitize clamps world depth records and repairs RegionStates / world coordinates");

        // ---- pre-activated regions refresh NPC rosters when the chapter advances ----
        int npcChapSeed = 0;
        var tmpChapD = SaveData.CreateNew("warrior");
        Story.Override = tmpChapD;
        for (int npcSeedCandidate = 1; npcSeedCandidate < 5000; npcSeedCandidate++)
        {
            tmpChapD.Chapter = 1;
            var roster1 = Story.NpcsForFloor(4, "warrior", npcSeedCandidate);
            tmpChapD.Chapter = 2;
            var roster2 = Story.NpcsForFloor(4, "warrior", npcSeedCandidate);
            if (string.Join(",", roster1) != string.Join(",", roster2)) { npcChapSeed = npcSeedCandidate; break; }
        }
        Story.Override = null;
        var npcChapD = SaveData.CreateNew("warrior");
        npcChapD.FloorSeed = npcChapSeed;
        g.ShowMenu();
        g.InGame = true;
        g.Data = npcChapD;
        g.EnterFloor(2); // active regions 1..4 (region 4 pre-activated under chapter 1)
        var npcLv = g.Level;
        if (npcLv != null && npcLv.Map != null && npcChapSeed != 0)
        {
            List<string> Region4NpcIds()
            {
                var list = new List<string>();
                foreach (var npc in npcLv.Npcs)
                {
                    if (npc == null || !IsInstanceValid(npc) || npc.Def == null) continue;
                    var cell = npcLv.Map.WorldToCell(npc.Position);
                    if (WorldMap.DepthAt(cell.X, cell.Y) == 4) list.Add(npc.Def.Id);
                }
                list.Sort();
                return list;
            }
            List<string> ExpectedNpcs(int chapter)
            {
                var tmp = new SaveData { ClassId = "warrior", Chapter = chapter };
                Story.Override = tmp;
                var e = Story.NpcsForFloor(4, "warrior", npcChapSeed);
                Story.Override = null;
                e.Sort();
                return e;
            }
            var beforeNpc = Region4NpcIds();
            var expChap1 = ExpectedNpcs(1);
            var expChap2 = ExpectedNpcs(2);
            npcChapD.Chapter = 2;
            npcLv.UpdateWorldRegions();
            var afterNpc = Region4NpcIds();
            Check(string.Join(",", beforeNpc) == string.Join(",", expChap1)
                  && string.Join(",", afterNpc) == string.Join(",", expChap2)
                  && string.Join(",", beforeNpc) != string.Join(",", afterNpc),
                "pre-activated regions refresh NPC rosters when the chapter advances");
        }

        // ---- death retry resets stale player combat state and transient level effects ----
        var retryFxD = SaveData.CreateNew("warrior");
        retryFxD.FloorSeed = 123456;
        g.ShowMenu();
        g.InGame = true;
        g.Data = retryFxD;
        g.EnterFloor(2);
        var retryFxLv = g.Level;
        if (retryFxLv != null && retryFxLv.Player != null)
        {
            var rp = retryFxLv.Player;
            var hydraDef = DataRegistry.SkillMap.TryGetValue("m_hydra", out var hd) ? hd : DataRegistry.Skills.Find(s => s.Effect == "summon");
            retryFxLv.SpawnProjectile(rp.Position + new Vector2(20, 0), Vector2.Right * 60f, true, 5f, DamageType.Fire, false, 0f, 5f, "fx/fireball.png", 2, 2, 10f, 3f);
            retryFxLv.SpawnGroundZone(rp, rp.Position + new Vector2(30, 0), 30f, 4f, 0.5f, 3f, 0f, DamageType.Fire, 0f, false, 0f);
            if (hydraDef != null) retryFxLv.SpawnSummon(rp, hydraDef, 10f, DamageType.Fire, 0f);
            rp.TakeDamage(9999999f, DamageType.Physical, 2);
            var atkTimerF = typeof(Player).GetField("_attackTimer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var pendSkillF = typeof(Player).GetField("_pendingSkill", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var animLockF = typeof(Player).GetField("_animLocked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var frenzyF = typeof(Player).GetField("_frenzyStacks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            atkTimerF?.SetValue(rp, 0.05f);
            pendSkillF?.SetValue(rp, 0);
            animLockF?.SetValue(rp, true);
            frenzyF?.SetValue(rp, 2);
            g.RetryFloor();
            var rp2 = g.Level?.Player;
            Check(g.Level == retryFxLv && rp2 != null && !rp2.Dead
                  && (float)(atkTimerF?.GetValue(rp2) ?? 0f) < 0f
                  && (int)(pendSkillF?.GetValue(rp2) ?? -1) == -1
                  && !(bool)(animLockF?.GetValue(rp2) ?? true)
                  && (int)(frenzyF?.GetValue(rp2) ?? 1) == 0
                  && g.Level.Projectiles.Count == 0 && g.Level.Zones.Count == 0 && g.Level.Summons.Count == 0,
                "death retry resets stale player combat state and transient level effects");
        }

        // ---- Boss Rush snapshot preserves world position / RegionStates and starts at full HP ----
        var rushWorldD = SaveData.CreateNew("warrior");
        rushWorldD.FloorSeed = 86420;
        g.ShowMenu();
        g.InGame = true;
        g.Data = rushWorldD;
        g.EnterFloor(2);
        var preRushLv = g.Level;
        if (preRushLv != null && preRushLv.Player != null && preRushLv.Map != null)
        {
            var r2w = preRushLv.Map.Region(2);
            Vector2 preRushPos = preRushLv.Map.CellCenter(r2w.LocalToWorld(r2w.Local.StartCell)) + new Vector2(4f, 2f);
            preRushLv.Player.Position = preRushPos;
            preRushLv.Player.Hp = preRushLv.Player.MaxHp * 0.3f;
            preRushLv.Map.RegionSave(2).ChestOpened = true;
            g.StartBossRush();
            Check(g.InBossRush && g.Level != null && g.Level.BossRushMode
                  && g.Level.Player != null && Mathf.Abs(g.Level.Player.Hp - g.Level.Player.MaxHp) < 0.5f,
                "Boss Rush starts at full HP after leaving the world level");
            g.EndBossRush();
            Check(!g.InBossRush && g.Data != rushWorldD
                  && Mathf.Abs(g.Data.WorldX - preRushPos.X) < 0.1f && Mathf.Abs(g.Data.WorldY - preRushPos.Y) < 0.1f
                  && g.Data.RegionStates.TryGetValue(2, out var r2State) && r2State.ChestOpened,
                "Boss Rush restore keeps hero world coordinates and RegionStates");
        }
        g.InGame = true;
        var presRushD = SaveData.CreateNew("warrior");
        presRushD.Level = 20; presRushD.Chapter = 6; presRushD.EndingSeen = true; presRushD.UnlockedEndless = true; presRushD.LifetimeMaxDepth = 20;
        g.Data = presRushD;
        g.InGame = true;
        g.StartBossRush();
        g.PrestigeReset();
        Check(g.InBossRush && g.Data.Prestige == 0 && g.Level != null && g.Level.BossRushMode,
            "prestige is blocked during Boss Rush (tower state stays isolated)");
        g.EndBossRush();
        ui.CloseAllPanels();
        g.Data = savedDataForPresArm;
        g.EnterFloor(1);
        ui.CloseAllPanels();

        // ---- trial shrine progress survives streaming / save-load / cross-region guard kills ----
        int trialSeed = 0, trialDepth = 0;
        for (int sc = 1; sc <= 4000 && trialSeed == 0; sc++)
        {
            var probe = new WorldMap(sc);
            probe.EnsureThrough(4);
            for (int d = 2; d <= 4 && trialSeed == 0; d++)
            {
                var pr = probe.Region(d);
                if (pr?.Local?.ShrineCell == null) continue;
                var ppos = probe.CellCenter(pr.LocalToWorld(pr.Local.ShrineCell.Value));
                if (new Rng(sc * 53 + (int)ppos.X * 7 + (int)ppos.Y * 13 + 11).Next(4) == 3)
                { trialSeed = sc; trialDepth = d; }
            }
        }
        Check(trialSeed != 0, "precondition: a trial shrine exists in the pre-activated region window");
        if (trialSeed != 0)
        {
            var trialD = SaveData.CreateNew("warrior");
            trialD.FloorSeed = trialSeed;
            g.ShowMenu();
            g.InGame = true;
            g.Data = trialD;
            g.EnterFloor(trialDepth);
            var tlv = g.Level;
            int guardCount = Shrine.TrialGuardCount(trialDepth);
            var tshrine = tlv?.Shrine;
            if (tlv != null && tshrine != null && tshrine.Kind == 3)
            {
                tshrine.Activate();
                var guards0 = tlv.Enemies.FindAll(e => IsInstanceValid(e) && e.TrialGuardIndex >= 0);
                var firstGuard = guards0.Find(e => e.TrialGuardIndex == 0);
                if (firstGuard != null) firstGuard.TakeDamage(999999f, DamageType.Physical, tlv.Player, false, true);
                var tsave = tlv.Map.RegionSave(trialDepth);
                Check(tshrine.TrialActive && tsave.ShrineTrialActive && tsave.ShrineTrialDead.Contains(0)
                      && guards0.Count == guardCount,
                    "trial shrine tracks defeated guards in region state");
                // streaming away unloads the trial region; returning only respawns surviving guards
                tlv.MoveToRegion(trialDepth + 3);
                bool unloaded = !tlv.IsRegionActive(trialDepth);
                tlv.MoveToRegion(trialDepth);
                var restored = tlv.Shrine;
                var guards1 = tlv.Enemies.FindAll(e => IsInstanceValid(e) && !e.Dead
                    && e.TrialGuardIndex >= 0 && e.RegionDepth == trialDepth);
                Check(unloaded && restored != null && restored.TrialActive && guards1.Count == guardCount - 1
                      && !guards1.Exists(e => e.TrialGuardIndex == 0) && tsave.ShrineTrialDead.Contains(0),
                    "trial shrine survives region streaming without respawning defeated guards");
                // killing the last guards from an adjacent region still completes the trial
                int achBefore = Achievements.Progress("ach_trial_3");
                tlv.MoveToRegion(trialDepth + 1);
                foreach (var gd in guards1)
                    if (IsInstanceValid(gd) && !gd.Dead) gd.TakeDamage(9999999f, DamageType.Physical, tlv.Player, false, true);
                if (g.Ui.RelicChoice != null && g.Ui.RelicChoice.Visible) g.Ui.RelicChoice.DebugChoose(0);
                Check(!tsave.ShrineTrialActive && tsave.ShrineTrialDead.Count == 0
                      && Achievements.Progress("ach_trial_3") > achBefore,
                    "trial guards killed from an adjacent region complete the trial and clear its save state");
                // save/load mid-trial keeps the partial progress
                g.Data.RegionStates.Remove(trialDepth);
                tlv.MoveToRegion(trialDepth);
                tlv.RefreshActiveRegions();
                var tshrine2 = tlv.Shrine;
                tshrine2?.Activate();
                var g2 = tlv.Enemies.Find(e => IsInstanceValid(e) && !e.Dead
                    && e.TrialGuardIndex == 0 && e.RegionDepth == trialDepth);
                if (g2 != null) g2.TakeDamage(9999999f, DamageType.Physical, tlv.Player, false, true);
                g.Save();
                var reloaded = g.Load();
                Check(reloaded.RegionStates.TryGetValue(trialDepth, out var rsTrial)
                      && rsTrial.ShrineTrialActive && rsTrial.ShrineTrialDead.Contains(0),
                    "mid-trial shrine progress persists in the v8 save");
                g.ShowMenu();
                g.ContinueGame();
                var gAfter = g.Level.Enemies.FindAll(e => IsInstanceValid(e) && !e.Dead
                    && e.TrialGuardIndex >= 0 && e.RegionDepth == trialDepth);
                Check(g.Level.Shrine != null && g.Level.Shrine.TrialActive && gAfter.Count == guardCount - 1
                      && !gAfter.Exists(e => e.TrialGuardIndex == 0),
                    "reloading mid-trial restores the shrine with only surviving guards");
            }
        }

        // ---- ground drops persist across save/load and region streaming ----
        var dropPersistD = SaveData.CreateNew("warrior");
        dropPersistD.FloorSeed = 777333;
        g.ShowMenu();
        g.InGame = true;
        g.Data = dropPersistD;
        g.EnterFloor(2);
        var dplv = g.Level;
        if (dplv != null && dplv.Map != null && dplv.Player != null)
        {
            var dpR2 = dplv.Map.Region(2);
            Vector2 dropPos = dplv.Map.CellCenter(dpR2.LocalToWorld(dpR2.Local.StartCell)) + new Vector2(96, 0);
            var itemDrop = ItemGenerator.MakeUnique(DataRegistry.Uniques[0], new Rng(42));
            var pkItem = dplv.DropItem(dropPos, itemDrop);
            var pkGold = dplv.DropGold(dropPos, 123);
            var pkPotion = dplv.DropPotion(dropPos);
            var dpSave = dplv.Map.RegionSave(2);
            Check(dpSave.Pickups.Count == 3 && pkItem.SaveRecord != null
                  && pkGold.SaveRecord != null && pkPotion.SaveRecord != null,
                "dropped items, gold and potions are recorded in the region save");
            g.Save();
            g.ShowMenu();
            g.ContinueGame();
            var reloadLv = g.Level;
            var reloadedPickups = reloadLv.Pickups.FindAll(p => IsInstanceValid(p) && p.SaveRegion == 2);
            var reloadedItem = reloadedPickups.Find(p => p.Type == Pickup.Kind.Item);
            var reloadedGold = reloadedPickups.Find(p => p.Type == Pickup.Kind.Gold);
            Check(reloadedPickups.Count == 3 && reloadedItem != null && reloadedItem.Item?.UniqueId == itemDrop.UniqueId
                  && reloadedGold != null && reloadedGold.GoldAmount == 123
                  && reloadLv.Map.RegionSave(2).Pickups.Count == 3,
                "save/load restores uncollected ground drops at their region coordinates");
            int invBefore = g.Data.Inventory.Count;
            reloadedItem.Collect();
            Check(g.Data.Inventory.Count == invBefore + 1 && reloadLv.Map.RegionSave(2).Pickups.Count == 2
                  && reloadedItem.SaveRecord == null,
                "collecting a persisted pickup removes its save record exactly once");
            g.Save();
            g.ShowMenu();
            g.ContinueGame();
            Check(g.Data.Inventory.Count == invBefore + 1 && g.Level.Map.RegionSave(2).Pickups.Count == 2
                  && g.Level.Pickups.FindAll(p => IsInstanceValid(p) && p.SaveRegion == 2).Count == 2,
                "collected drops are not duplicated or resurrected on reload");
            g.Level.MoveToRegion(5);
            bool streamedOut = g.Level.Pickups.FindAll(p => IsInstanceValid(p) && p.SaveRegion == 2).Count == 0;
            g.Level.MoveToRegion(2);
            Check(streamedOut && g.Level.Pickups.FindAll(p => IsInstanceValid(p) && p.SaveRegion == 2).Count == 2,
                "streaming out and back restores persisted pickups without duplicates");
            g.RetryFloor();
            Check(g.Level.Map.RegionSave(2).Pickups.Count == 0
                  && g.Level.Pickups.FindAll(p => IsInstanceValid(p) && p.SaveRegion == 2).Count == 0,
                "death retry clears remaining pickups in the reset region");
        }

        // ---- sanitize repairs trial state and invalid/corrupt ground pickups ----
        var badDropSave = SaveData.CreateNew("warrior");
        var validPickupItem = ItemGenerator.MakeUnique(DataRegistry.Uniques[0], new Rng(7));
        badDropSave.RegionStates = new Dictionary<int, WorldRegionSave>
        {
            [2] = new WorldRegionSave
            {
                ShrineTrialActive = true, ShrineUsed = false,
                ShrineTrialDead = new List<int> { -1, 0, 9, 0, 2 },
                Pickups = new List<WorldPickupSave>
                {
                    null,
                    new WorldPickupSave { Kind = -1, X = 0, Y = 0 },
                    new WorldPickupSave { Kind = 0, X = float.NaN, Y = 10, Item = validPickupItem },
                    new WorldPickupSave { Kind = 0, X = -50, Y = 1e9f, Item = new ItemInstance { BaseId = "nonexistent" } },
                    new WorldPickupSave { Kind = 1, X = -50, Y = 1e9f, Gold = -5 },
                    new WorldPickupSave { Kind = 1, X = 120, Y = 240, Gold = 77 },
                }
            }
        };
        sanitize?.Invoke(null, new object[] { badDropSave });
        var bdState = badDropSave.RegionStates[2];
        Check(!bdState.ShrineTrialActive && bdState.ShrineTrialDead.Count == 0
              && bdState.Pickups.Count == 2
              && bdState.Pickups.Exists(p => p.Kind == 0 && p.Item == validPickupItem && p.X == 0f
                  && p.Y <= WorldMap.Rows * WorldMap.RegionSize * Level.Tile - 1f)
              && bdState.Pickups.Exists(p => p.Kind == 1 && p.Gold == 77 && p.X == 120f && p.Y == 240f),
            "sanitize repairs trial state and drops invalid/corrupt ground pickups");

        // ---- follow minimap hides consumed interactive prop markers ----
        var mapMarkerSave = new WorldRegionSave();
        Check(HudOverlay.PropMarkerVisible(null, "chest")
              && HudOverlay.PropMarkerVisible(mapMarkerSave, "chest")
              && HudOverlay.PropMarkerVisible(mapMarkerSave, "shrine")
              && HudOverlay.PropMarkerVisible(mapMarkerSave, "campfire")
              && HudOverlay.PropMarkerVisible(mapMarkerSave, "stele")
              && HudOverlay.PropMarkerVisible(mapMarkerSave, "altar"),
            "follow minimap marks untouched interactive props");
        mapMarkerSave.ChestOpened = true;
        mapMarkerSave.ShrineUsed = true;
        mapMarkerSave.CampfireRested = true;
        mapMarkerSave.SteleUsed = true;
        Check(!HudOverlay.PropMarkerVisible(mapMarkerSave, "chest")
              && !HudOverlay.PropMarkerVisible(mapMarkerSave, "shrine")
              && !HudOverlay.PropMarkerVisible(mapMarkerSave, "campfire")
              && !HudOverlay.PropMarkerVisible(mapMarkerSave, "stele")
              && HudOverlay.PropMarkerVisible(mapMarkerSave, "altar"),
            "follow minimap hides consumed chest, shrine, campfire and stele markers");

        // ---- vow steles and gather nodes: placement, persistence and streaming ----
        var propProbe = new WorldMap(424242);
        propProbe.EnsureThrough(12);
        bool propCellsOk = true;
        for (int d = 1; d <= 12; d++)
        {
            var pl = propProbe.Region(d)?.Local;
            if (pl == null) { propCellsOk = false; continue; }
            if (d == 1 && pl.GatherSpots.Count < 1) propCellsOk = false;
            if (d >= 2 && pl.GatherSpots.Count < 2) propCellsOk = false;
            if (pl.SteleCell.HasValue && (!pl.IsFloor(pl.SteleCell.Value.X, pl.SteleCell.Value.Y)
                || (pl.ChestCell.HasValue && pl.SteleCell.Value == pl.ChestCell.Value)
                || (pl.ShrineCell.HasValue && pl.SteleCell.Value == pl.ShrineCell.Value))) propCellsOk = false;
            var seenGather = new HashSet<Vector2I>();
            foreach (var propSpot in pl.GatherSpots)
            {
                if (!pl.IsFloor(propSpot.Cell.X, propSpot.Cell.Y)) propCellsOk = false;
                if (!seenGather.Add(propSpot.Cell)) propCellsOk = false;
                if ((pl.ChestCell.HasValue && propSpot.Cell == pl.ChestCell.Value)
                    || (pl.ShrineCell.HasValue && propSpot.Cell == pl.ShrineCell.Value)
                    || (pl.SteleCell.HasValue && propSpot.Cell == pl.SteleCell.Value)
                    || (pl.AltarCell.HasValue && propSpot.Cell == pl.AltarCell.Value)
                    || (pl.CampfireCell.HasValue && propSpot.Cell == pl.CampfireCell.Value)
                    || propSpot.Cell == pl.StairsCell
                    || (pl.BossCell.HasValue && propSpot.Cell == pl.BossCell.Value)) propCellsOk = false;
            }
        }
        Check(propCellsOk, "vow stele and gather nodes are placed on free floor cells without overlapping region props");

        int vowSeed = 0, vowDepth = 0;
        for (int sc = 1; sc <= 4000 && vowSeed == 0; sc++)
        {
            var probe = new WorldMap(sc);
            probe.EnsureThrough(4);
            for (int d = 2; d <= 4 && vowSeed == 0; d++)
            {
                if (probe.Region(d)?.Local?.SteleCell == null) continue;
                vowSeed = sc;
                vowDepth = d;
            }
        }
        Check(vowSeed != 0, "precondition: a vow stele exists in a pre-activated region");
        if (vowSeed != 0)
        {
            var vowD = SaveData.CreateNew("warrior");
            vowD.FloorSeed = vowSeed;
            g.ShowMenu();
            g.InGame = true;
            g.Data = vowD;
            g.EnterFloor(vowDepth);
            var vowLv = g.Level;
            var vowStele = vowLv?.Stele;
            int vowGuardCount = Stele.GuardCount(vowDepth);
            if (vowLv != null && vowStele != null)
            {
                vowStele.Activate();
                var vowGuards = vowLv.Enemies.FindAll(e => IsInstanceValid(e) && e.SteleGuardIndex >= 0);
                var vowSave = vowLv.Map.RegionSave(vowDepth);
                Check(vowStele.Used && vowStele.TrialActive && vowSave.SteleUsed && vowSave.SteleActive
                      && vowSave.SteleDead.Count == 0 && vowGuards.Count == vowGuardCount
                      && vowGuards.Exists(e => e.SteleGuardIndex == 0 && e.Elite),
                    "vow stele activation spawns an elite pack and marks the region save");
                var vowFirst = vowGuards.Find(e => e.SteleGuardIndex == 0);
                if (vowFirst != null) vowFirst.TakeDamage(999999f, DamageType.Physical, vowLv.Player, false, true);
                Check(vowStele.TrialActive && vowSave.SteleDead.Contains(0),
                    "killing a vow stele guard records its index in region state");
                // streaming away unloads the region; returning only respawns surviving guards
                vowLv.MoveToRegion(vowDepth + 3);
                bool vowUnloaded = !vowLv.IsRegionActive(vowDepth);
                vowLv.MoveToRegion(vowDepth);
                var vowRestored = vowLv.Stele;
                var vowGuards1 = vowLv.Enemies.FindAll(e => IsInstanceValid(e) && !e.Dead
                    && e.SteleGuardIndex >= 0 && e.RegionDepth == vowDepth);
                Check(vowUnloaded && vowRestored != null && vowRestored.TrialActive
                      && vowGuards1.Count == vowGuardCount - 1
                      && !vowGuards1.Exists(e => e.SteleGuardIndex == 0) && vowSave.SteleDead.Contains(0),
                    "vow stele survives region streaming without respawning defeated guards");
                // killing the remaining guards from an adjacent region still fulfills the vow
                int vowGold0 = g.Data.Gold, vowEmbers0 = g.Data.Embers, vowInv0 = g.Data.Inventory.Count;
                vowLv.MoveToRegion(vowDepth + 1);
                foreach (var vg in vowGuards1)
                    if (IsInstanceValid(vg) && !vg.Dead) vg.TakeDamage(9999999f, DamageType.Physical, vowLv.Player, false, true);
                Check(!vowSave.SteleActive && vowSave.SteleDead.Count == 0 && vowSave.SteleUsed
                      && g.Data.Gold > vowGold0 && g.Data.Embers > vowEmbers0
                      && g.Data.Inventory.Count == vowInv0 + 1,
                    "clearing vow stele guards from an adjacent region grants its one-time reward");
                // save/load mid-challenge keeps the partial guard progress
                vowD.RegionStates.Remove(vowDepth);
                vowLv.MoveToRegion(vowDepth);
                vowLv.RefreshActiveRegions();
                var vowStele2 = vowLv.Stele;
                vowStele2?.Activate();
                var vowSecond = vowLv.Enemies.Find(e => IsInstanceValid(e) && !e.Dead
                    && e.SteleGuardIndex == 0 && e.RegionDepth == vowDepth);
                if (vowSecond != null) vowSecond.TakeDamage(9999999f, DamageType.Physical, vowLv.Player, false, true);
                g.Save();
                var vowReload = g.Load();
                Check(vowReload.RegionStates.TryGetValue(vowDepth, out var rsVow)
                      && rsVow.SteleUsed && rsVow.SteleActive && rsVow.SteleDead.Contains(0),
                    "mid-challenge vow stele progress persists in the v8 save");
                g.ShowMenu();
                g.ContinueGame();
                var vowAfter = g.Level.Enemies.FindAll(e => IsInstanceValid(e) && !e.Dead
                    && e.SteleGuardIndex >= 0 && e.RegionDepth == vowDepth);
                Check(g.Level.Stele != null && g.Level.Stele.TrialActive && vowAfter.Count == vowGuardCount - 1
                      && !vowAfter.Exists(e => e.SteleGuardIndex == 0),
                    "reloading mid-challenge restores the vow stele with only surviving guards");
            }
        }

        // ---- gather nodes: collection, streaming and save/load persistence ----
        var gatD = SaveData.CreateNew("warrior");
        gatD.FloorSeed = 424242;
        g.ShowMenu();
        g.InGame = true;
        g.Data = gatD;
        g.EnterFloor(1);
        var gatLv = g.Level;
        if (gatLv != null && gatLv.Player != null)
        {
            var gatNode = gatLv.GatherNodes.Find(n => IsInstanceValid(n) && n.RegionDepth == 1);
            var gatRegion = gatLv.Map.Region(1);
            Check(gatRegion != null && gatRegion.Local.GatherSpots.Count >= 1 && gatNode != null,
                "regions generate collectible gather nodes and activate them");
            if (gatNode != null)
            {
                var gatSave = gatLv.Map.RegionSave(1);
                int gatSpot = gatNode.SpotIndex;
                int gatEmbers0 = g.Data.Embers, gatPots0 = g.Data.Potions, gatGold0 = g.Data.Gold, gatInv0 = g.Data.Inventory.Count;
                int gatGems0 = 0;
                foreach (var kv in g.Data.Gems) gatGems0 += kv.Value;
                gatNode.Gather();
                int gatGems1 = 0;
                foreach (var kv in g.Data.Gems) gatGems1 += kv.Value;
                Check(gatNode.Consumed && gatSave.GatheredNodes.Contains(gatSpot)
                      && (g.Data.Embers > gatEmbers0 || g.Data.Potions > gatPots0 || g.Data.Gold > gatGold0
                          || gatGems1 > gatGems0 || g.Data.Inventory.Count > gatInv0),
                    "gathering a node consumes it, records the region save and grants resources");
                gatLv.MoveToRegion(4);
                bool gatUnloaded = !gatLv.IsRegionActive(1);
                gatLv.MoveToRegion(1);
                var gatAfter = gatLv.GatherNodes.FindAll(n => IsInstanceValid(n) && n.RegionDepth == 1);
                Check(gatUnloaded && gatAfter.Count == gatRegion.Local.GatherSpots.Count - 1
                      && !gatAfter.Exists(n => n.SpotIndex == gatSpot),
                    "streaming away and back does not respawn a collected gather node");
                g.Save();
                g.ShowMenu();
                g.ContinueGame();
                Check(g.Data.RegionStates.TryGetValue(1, out var rsGat) && rsGat.GatheredNodes.Contains(gatSpot)
                      && !g.Level.GatherNodes.Exists(n => IsInstanceValid(n) && n.RegionDepth == 1 && n.SpotIndex == gatSpot),
                    "collected gather nodes persist in the save and stay depleted after reload");
            }
        }

        // ---- region exploration progress and one-time full-clear reward ----
        var explD = SaveData.CreateNew("warrior");
        explD.FloorSeed = 424242;
        g.ShowMenu();
        g.InGame = true;
        g.Data = explD;
        g.EnterFloor(1);
        var explLv = g.Level;
        if (explLv != null && explLv.Player != null)
        {
            var (explDone0, explTotal0) = explLv.Map.RegionExploration(1);
            Check(explTotal0 >= 3 && explDone0 == 0,
                "region exploration starts empty with its full objective count");
            var explSave = explLv.Map.RegionSave(1);
            int explGold0 = g.Data.Gold;
            var explChest = explLv.Chests.Find(c => IsInstanceValid(c) && c.RegionDepth == 1);
            explChest?.Open();
            Check(!explSave.ExplorationRewardClaimed,
                "partial exploration does not grant the completion reward");
            explLv.Campfire?.Rest();
            foreach (var gn in explLv.GatherNodes.FindAll(n => IsInstanceValid(n) && n.RegionDepth == 1 && !n.Consumed))
                gn.Gather();
            var (explDone1, explTotal1) = explLv.Map.RegionExploration(1);
            Check(explDone1 == explTotal1 && explSave.ExplorationRewardClaimed && g.Data.Gold >= explGold0 + 72,
                "clearing every region objective grants the one-time exploration reward");
            int explGoldAfter = g.Data.Gold;
            explLv.CheckRegionExploration(1);
            Check(g.Data.Gold == explGoldAfter,
                "exploration completion reward is granted only once");
            g.Save();
            g.ShowMenu();
            g.ContinueGame();
            var (explDone2, explTotal2) = g.Level.Map.RegionExploration(1);
            Check(g.Level.Map.RegionSave(1).ExplorationRewardClaimed && explDone2 == explTotal2,
                "exploration completion state persists across save/load");
        }

        // ---- sanitize repairs vow stele and gather node region state ----
        var badExploreSave = SaveData.CreateNew("warrior");
        badExploreSave.RegionStates = new Dictionary<int, WorldRegionSave>
        {
            [5] = new WorldRegionSave
            {
                SteleUsed = false, SteleActive = true,
                SteleDead = new List<int> { -1, 0, 9, 2, 2 },
                GatheredNodes = new List<int> { -1, 0, 99, 1, 1 },
            },
            [6] = new WorldRegionSave
            {
                SteleUsed = true, SteleActive = true,
                SteleDead = new List<int> { 0, 1, 1 },
                GatheredNodes = new List<int> { 3, 3, -2 },
            },
        };
        sanitize?.Invoke(null, new object[] { badExploreSave });
        var bw5 = badExploreSave.RegionStates[5];
        var bw6 = badExploreSave.RegionStates[6];
        Check(!bw5.SteleActive && bw5.SteleDead.Count == 0
              && bw5.GatheredNodes.Count == 2 && bw5.GatheredNodes.Contains(0) && bw5.GatheredNodes.Contains(1)
              && bw6.SteleActive && bw6.SteleDead.Count == 2
              && bw6.GatheredNodes.Count == 1 && bw6.GatheredNodes[0] == 3,
            "sanitize repairs vow stele and gather node region state");

        // ---- region generation keeps the pre-existing (legacy) layout for identical seeds ----
        // Golden hashes captured from the generator before the vow-stele / gather-node content
        // was added. Existing v8 saves store spawn indices and prop flags per region, so the
        // new content must only append rng draws after every legacy draw.
        var legacyGolden = new (int seed, int depth, ulong hash)[]
        {
            (20241229, 1, 56534593227524472UL), (20241229, 2, 13647834982493424698UL),
            (20241229, 3, 6952830935563635871UL), (20241229, 4, 11490440023307693237UL),
            (20241229, 5, 241567697611031430UL), (20241229, 6, 3961287972566568486UL),
            (424242, 1, 17529946671631708973UL), (424242, 2, 14050379331665098454UL),
            (424242, 3, 743431373179950471UL),
            (12345, 1, 9697849604641992172UL), (12345, 2, 2312522335922225348UL),
            (12345, 3, 3231757568700088221UL),
        };
        bool legacyLayoutOk = true;
        foreach (var (fseed, fdepth, fhash) in legacyGolden)
        {
            if (RegionFingerprint(DungeonGenerator.Generate(fseed, fdepth)) != fhash)
            {
                legacyLayoutOk = false;
                break;
            }
        }
        Check(legacyLayoutOk, "seeded region generation keeps the legacy layout (old v8 saves stay in place)");

        // ---- follow minimap clips markers to the 80x80 window (explored far tiles) ----
        Check(HudOverlay.MinimapCellVisible(20, 30, 10, 20, 80)
              && HudOverlay.MinimapCellVisible(89, 99, 10, 20, 80)
              && !HudOverlay.MinimapCellVisible(9, 30, 10, 20, 80)
              && !HudOverlay.MinimapCellVisible(90, 30, 10, 20, 80)
              && !HudOverlay.MinimapCellVisible(20, 19, 10, 20, 80)
              && !HudOverlay.MinimapCellVisible(20, 100, 10, 20, 80),
            "follow minimap clips markers to the 80x80 window (far explored tiles stay hidden)");

        // ---- prop clicks resolve props in neighbouring streamed regions ----
        int nbSeed = 0, nbDepth = 0;
        for (int sc = 1; sc <= 2000 && nbSeed == 0; sc++)
        {
            var probe = new WorldMap(sc);
            probe.EnsureThrough(6);
            for (int d = 1; d <= 5 && nbSeed == 0; d++)
            {
                var l0 = probe.Region(d)?.Local;
                var l1 = probe.Region(d + 1)?.Local;
                if (l0 != null && l1 != null && l0.SteleCell.HasValue && l1.SteleCell.HasValue)
                {
                    nbSeed = sc;
                    nbDepth = d;
                }
            }
        }
        Check(nbSeed != 0, "precondition: two adjacent regions both contain a vow stele");
        if (nbSeed != 0)
        {
            var nbD = SaveData.CreateNew("warrior");
            nbD.FloorSeed = nbSeed;
            g.ShowMenu();
            g.InGame = true;
            g.Data = nbD;
            g.EnterFloor(nbDepth);
            var nbLv = g.Level;
            var nbMap = nbLv?.Map;
            if (nbLv != null && nbLv.Player != null && nbMap != null)
            {
                var curReg = nbMap.Region(nbDepth);
                var nextReg = nbMap.Region(nbDepth + 1);
                Vector2 nextCampWp = nbMap.CellCenter(nextReg.LocalToWorld(nextReg.Local.CampfireCell.Value)) + new Vector2(0, -8);
                Vector2 nextAltarWp = nbMap.CellCenter(nextReg.LocalToWorld(nextReg.Local.AltarCell.Value)) + new Vector2(0, -8);
                Vector2 nextSteleWp = nbMap.CellCenter(nextReg.LocalToWorld(nextReg.Local.SteleCell.Value)) + new Vector2(0, -8);
                Vector2 curSteleWp = nbMap.CellCenter(curReg.LocalToWorld(curReg.Local.SteleCell.Value)) + new Vector2(0, -8);
                var nbCamp = nbLv.GetCampfireAt(nextCampWp);
                var nbAltar = nbLv.GetAltarAt(nextAltarWp);
                var nbStele = nbLv.GetSteleAt(nextSteleWp);
                Check(nbStele != null && nbStele != nbLv.Stele && nbStele.RegionDepth == nbDepth + 1
                      && nbStele.TrialActive == false && nbStele.Used == false
                      && nbCamp != null && nbCamp != nbLv.Campfire && nbCamp.RegionDepth == nbDepth + 1
                      && nbAltar != null && nbAltar != nbLv.Altar && nbLv.Altar != null
                      && nbLv.GetSteleAt(curSteleWp) == nbLv.Stele
                      && nbLv.GetCampfireAt(nbLv.Campfire.Position + new Vector2(0, -8)) == nbLv.Campfire,
                    "prop lookups resolve stele / campfire / altar in neighbouring streamed regions");
            }
        }

        // ---- unreachable interaction aborts instead of running A* every frame ----
        var interactD = SaveData.CreateNew("warrior");
        interactD.FloorSeed = 334455;
        g.ShowMenu();
        g.InGame = true;
        g.Data = interactD;
        g.EnterFloor(1);
        var ilv = g.Level;
        if (ilv != null && ilv.Map != null && ilv.Player != null)
        {
            ilv.Map.EnsureThrough(5);
            ilv.SyncDirtyTiles();
            ilv.MoveToRegion(3); // gate 3 -> 4 is still sealed
            var r4 = ilv.Map.Region(4);
            Vector2 unreachable = ilv.Map.CellCenter(r4.LocalToWorld(r4.Local.StartCell));
            bool interactFired = false;
            ilv.Player.WalkToInteract(unreachable, () => interactFired = true);
            for (int f = 0; f < 36; f++) ilv.Player._Process(0.016f);
            Check(ilv.Map.IsExitLocked(3) && ilv.Player.Interact == null && !interactFired
                  && ilv.Player.InteractRepathCount <= 3 && ilv.Player.InteractRepathCount > 0,
                "unreachable interaction aborts after throttled repaths instead of per-frame A*");
            bool nearFired = false;
            ilv.Player.WalkToInteract(ilv.Player.Position + new Vector2(10, 0), () => nearFired = true);
            Check(nearFired && ilv.Player.Interact == null,
                "reachable interaction still fires immediately");
        }

        // ---- freeze reaction uses the enemy's own region modifier, not the hero's ----
        var freezeD = SaveData.CreateNew("warrior");
        freezeD.FloorSeed = 778899;
        g.ShowMenu();
        g.InGame = true;
        g.Data = freezeD;
        g.EnterFloor(2);
        var flv = g.Level;
        if (flv != null && flv.Map != null && flv.Player != null)
        {
            flv.Map.EnsureThrough(3);
            flv.SyncDirtyTiles();
            var freezeEnemy = new Enemy { Level = flv, RegionDepth = 3 };
            freezeEnemy.Init(DataRegistry.Monsters["skeleton"], 3, false, new Rng(3));
            flv.Enemies.Add(freezeEnemy);
            flv.AddChild(freezeEnemy);
            flv.Map.Region(2).Local.ModifierId = "winter"; // +0.3s freeze on hero's region only
            flv.Map.Region(3).Local.ModifierId = "greed";  // no freeze bonus on enemy's region
            freezeEnemy.StunTimeLeftResetForTest();
            freezeEnemy.TakeDamage(1f, DamageType.Cold, flv.Player, false, true);
            freezeEnemy.TakeDamage(1f, DamageType.Cold, flv.Player, false, true);
            float freezeWithoutRegionWinter = freezeEnemy.StunTimeLeft;
            flv.Map.Region(2).Local.ModifierId = "greed";
            flv.Map.Region(3).Local.ModifierId = "winter";
            freezeEnemy.StunTimeLeftResetForTest();
            freezeEnemy.TakeDamage(1f, DamageType.Cold, flv.Player, false, true);
            freezeEnemy.TakeDamage(1f, DamageType.Cold, flv.Player, false, true);
            float freezeWithRegionWinter = freezeEnemy.StunTimeLeft;
            Check(Mathf.Abs(freezeWithoutRegionWinter - 1.4f) < 0.05f
                  && Mathf.Abs(freezeWithRegionWinter - 1.7f) < 0.05f,
                "freeze reaction applies the winter modifier of the enemy's region");
            freezeEnemy.QueueFree();
            flv.Enemies.Remove(freezeEnemy);
        }

        // ---- HUD shows open-world region names and Boss Rush wave labels ----
        Check(HudBar.RightDepthLabel(false, 0, 21) == "第21层"
              && HudBar.RightDepthLabel(true, 3, 16) == "第3波"
              && HudOverlay.MapCaption(false, 21) == "烬火王庭 · M 总览"
              && HudOverlay.MapCaption(true, 10) == "试炼塔竞技场",
            "HUD shows region names in the open world and wave labels in Boss Rush");

        // ================= open-world content: bounty champions + sealed vaults =================
        Story.Override = null;
        Check(DataRegistry.Bounties.Count >= 5
              && DataRegistry.Bounties.TrueForAll(b => b != null && !string.IsNullOrEmpty(b.Id) && b.Weight > 0
                  && DataRegistry.Monsters.ContainsKey(b.Monster ?? "") && DataRegistry.Bounty(b.Id) == b)
              && DataRegistry.Vault != null && DataRegistry.Vault.Gold > 0
              && DataRegistry.Achievements.Exists(a => a.Id == "ach_bounty_5" && a.Event == "bounty_kill")
              && DataRegistry.Achievements.Exists(a => a.Id == "ach_vault_3" && a.Event == "vault_open"),
            "bounty / vault encounter data loaded and cross-referenced");

        // generation: placement rules, vault => champion, determinism, depth gating
        var encProbe = new WorldMap(424242);
        encProbe.EnsureThrough(15);
        bool encPlacementOk = encProbe.Region(1)?.Local?.ChampionCell == null && encProbe.Region(1)?.Local?.VaultCell == null;
        for (int ed = 1; ed <= 15; ed++)
        {
            var el = encProbe.Region(ed)?.Local;
            if (el == null) continue;
            if (el.VaultCell.HasValue && !el.ChampionCell.HasValue) encPlacementOk = false;
            if (el.VaultCell.HasValue && ed < 3) encPlacementOk = false;
            if (el.ChampionCell.HasValue)
            {
                var cc = el.ChampionCell.Value;
                if (!el.IsFloor(cc.X, cc.Y) || cc == el.StartCell || cc == el.StairsCell || cc == el.ChestCell
                    || cc == el.ShrineCell || cc == el.SteleCell || cc == el.AltarCell || cc == el.CampfireCell
                    || cc == el.BossCell || cc == el.NpcCell || cc == el.NpcCell2
                    || el.GatherSpots.Exists(g2 => g2.Cell == cc) || el.Spawns.Exists(sp2 => sp2.Cell == cc)
                    || el.Torches.Contains(cc) || DataRegistry.Bounty(el.ChampionBountyId) == null) encPlacementOk = false;
            }
            if (el.VaultCell.HasValue)
            {
                var vc = el.VaultCell.Value;
                if (!el.IsFloor(vc.X, vc.Y) || vc == el.ChampionCell || vc == el.StartCell || vc == el.StairsCell
                    || vc == el.ChestCell || vc == el.ShrineCell || vc == el.SteleCell || vc == el.AltarCell
                    || vc == el.CampfireCell || vc == el.BossCell || vc == el.NpcCell || vc == el.NpcCell2
                    || el.GatherSpots.Exists(g2 => g2.Cell == vc) || el.Spawns.Exists(sp2 => sp2.Cell == vc)
                    || el.Torches.Contains(vc)) encPlacementOk = false;
            }
        }
        var encRegen = DungeonGenerator.Generate(424242, 5);
        if (encProbe.Region(5)?.Local != null)
        {
            var l5 = encProbe.Region(5).Local;
            if (l5.ChampionCell != encRegen.ChampionCell || l5.VaultCell != encRegen.VaultCell
                || l5.ChampionBountyId != encRegen.ChampionBountyId) encPlacementOk = false;
        }
        Check(encPlacementOk, "champion / vault cells are deterministic, depth-gated and placed on free floor cells");

        int encSeed = 0, encDepth = 0;
        for (int sc = 1; sc <= 600 && encSeed == 0; sc++)
        {
            var probe = new WorldMap(sc);
            probe.EnsureThrough(7);
            for (int d = 3; d <= 6 && encSeed == 0; d++)
            {
                var el = probe.Region(d)?.Local;
                if (el != null && el.ChampionCell.HasValue && el.VaultCell.HasValue) { encSeed = sc; encDepth = d; }
            }
        }
        Check(encSeed != 0, "precondition: a region with both a bounty champion and a sealed vault exists");
        if (encSeed != 0)
        {
            var encD = SaveData.CreateNew("warrior");
            encD.FloorSeed = encSeed;
            g.ShowMenu();
            g.InGame = true;
            g.Data = encD;
            g.EnterFloor(encDepth);
            var encLv = g.Level;
            var encMap = encLv?.Map;
            var encLocal = encMap?.Region(encDepth)?.Local;
            if (encLv != null && encMap != null && encLocal != null && encLv.Player != null)
            {
                var champ = encLv.Enemies.Find(e => IsInstanceValid(e) && !e.Dead && e.IsBounty && e.RegionDepth == encDepth);
                Check(champ != null && champ.Elite && champ.BountyId == encLocal.ChampionBountyId
                      && (champ.DisplayName ?? "").StartsWith("悬赏")
                      && encLv.Vault != null && encLv.Vault.RegionDepth == encDepth && !encLv.Vault.Opened
                      && encLv.GetVaultAt(encLv.Vault.Position + new Vector2(0, -8)) == encLv.Vault,
                    "entering a region spawns its bounty champion (elite, named) and sealed vault");
                var encSave = encMap.RegionSave(encDepth);
                if (champ != null && encLv.Vault != null)
                {
                    // locked vault refuses to open before the champion falls
                    int encGoldLock0 = g.Data.Gold;
                    int encEmbersLock0 = g.Data.Embers;
                    int encInvLock0 = g.Data.Inventory.Count;
                    encLv.Vault.Open();
                    Check(!encLv.Vault.Opened && !encSave.VaultOpened
                          && g.Data.Gold == encGoldLock0 && g.Data.Embers == encEmbersLock0 && g.Data.Inventory.Count == encInvLock0,
                        "sealed vault stays locked (no reward) until its bounty champion is defeated");

                    int expTotalExpected = 1 + (encLocal.ChestCell.HasValue ? 1 : 0) + (encLocal.ShrineCell.HasValue ? 1 : 0)
                        + (encLocal.SteleCell.HasValue ? 1 : 0) + encLocal.GatherSpots.Count
                        + (encLocal.BossCell.HasValue ? 1 : 0) + 1 + 1;
                    int expDoneBefore = encMap.RegionExploration(encDepth).Done;
                    var (encTotalBefore, _) = (encMap.RegionExploration(encDepth).Total, 0);
                    Check(encTotalBefore == expTotalExpected && expDoneBefore == 0,
                        "region exploration counts champion and vault as objectives");

                    int encGold0 = g.Data.Gold, encEmbers0 = g.Data.Embers, encInv0 = g.Data.Inventory.Count;
                    int encGems0 = 0;
                    foreach (var kv in g.Data.Gems) encGems0 += kv.Value;
                    int encPickups0 = encMap.RegionSave(encDepth).Pickups.Count;
                    champ.TakeDamage(9999999f, DamageType.Physical, encLv.Player, false, true);
                    int encGems1 = 0;
                    foreach (var kv in g.Data.Gems) encGems1 += kv.Value;
                    Check(encSave.ChampionDefeated && g.Data.Gold > encGold0 && g.Data.Embers > encEmbers0
                          && encGems1 > encGems0 && (g.Data.Inventory.Count > encInv0 || encSave.Pickups.Count > encPickups0)
                          && Achievements.Progress("ach_bounty_5") >= 1,
                        "defeating the bounty champion grants its one-time reward, gem and item");

                    encGold0 = g.Data.Gold; encEmbers0 = g.Data.Embers; encInv0 = g.Data.Inventory.Count;
                    encPickups0 = encSave.Pickups.Count;
                    encLv.Vault.Open();
                    Check(encLv.Vault.Opened && encSave.VaultOpened && g.Data.Gold > encGold0 && g.Data.Embers > encEmbers0
                          && (g.Data.Inventory.Count > encInv0 || encSave.Pickups.Count > encPickups0)
                          && Achievements.Progress("ach_vault_3") >= 1,
                        "vault opens after the champion's key and grants gold / embers / rare+ item");
                    encLv.Vault.Open(); // idempotent
                    var (encDone, encTotal) = encMap.RegionExploration(encDepth);
                    Check(encTotal == expTotalExpected && encDone >= 2, "champion and vault kills advance region exploration");

                    // streaming out and back: defeated champion / opened vault must not respawn
                    encLv.MoveToRegion(encDepth + 3);
                    encLv.MoveToRegion(encDepth);
                    var champAfterStream = encLv.Enemies.Find(e => IsInstanceValid(e) && !e.Dead && e.IsBounty && e.RegionDepth == encDepth);
                    Check(champAfterStream == null && encLv.Vault == null && encSave.ChampionDefeated && encSave.VaultOpened,
                        "streaming out and back keeps champion defeated and vault opened");

                    // save / load persistence
                    g.Save();
                    g.ShowMenu();
                    g.ContinueGame();
                    var reloadEnc = g.Level?.Map?.RegionSave(encDepth);
                    Check(reloadEnc != null && reloadEnc.ChampionDefeated && reloadEnc.VaultOpened
                          && g.Level.Vault == null
                          && g.Level.Enemies.Find(e => IsInstanceValid(e) && !e.Dead && e.IsBounty && e.RegionDepth == encDepth) == null,
                        "champion / vault state persists across save and reload");

                    // death retry resets the region: champion and vault come back
                    g.RetryFloor();
                    var retrySave = g.Level?.Map?.RegionSave(encDepth);
                    var retryChamp = g.Level?.Enemies.Find(e => IsInstanceValid(e) && !e.Dead && e.IsBounty && e.RegionDepth == encDepth);
                    Check(retrySave != null && !retrySave.ChampionDefeated && !retrySave.VaultOpened
                          && retryChamp != null && g.Level.Vault != null && !g.Level.Vault.Opened,
                        "death retry respawns the bounty champion and re-seals the vault");
                }
            }
        }

        // sanitize: an opened vault without a defeated champion is repaired
        var badEncSave = SaveData.CreateNew("warrior");
        badEncSave.RegionStates = new Dictionary<int, WorldRegionSave>
        {
            [4] = new WorldRegionSave { ChampionDefeated = false, VaultOpened = true },
            [5] = new WorldRegionSave { ChampionDefeated = true, VaultOpened = true },
        };
        sanitize?.Invoke(null, new object[] { badEncSave });
        Check(!badEncSave.RegionStates[4].VaultOpened && badEncSave.RegionStates[4].ChampionDefeated == false
              && badEncSave.RegionStates[5].VaultOpened && badEncSave.RegionStates[5].ChampionDefeated,
            "sanitize clears VaultOpened when its region champion was not defeated");

        // minimap / HUD marker helpers understand champion and vault
        var cmSave = new WorldRegionSave();
        Check(HudOverlay.PropMarkerVisible(cmSave, "champion") && HudOverlay.PropMarkerVisible(cmSave, "vault"),
            "follow minimap marks untouched champion and locked vault");
        cmSave.ChampionDefeated = true;
        Check(!HudOverlay.PropMarkerVisible(cmSave, "champion") && HudOverlay.PropMarkerVisible(cmSave, "vault"),
            "follow minimap hides the defeated champion marker");
        cmSave.VaultOpened = true;
        Check(!HudOverlay.PropMarkerVisible(cmSave, "vault"),
            "follow minimap hides the opened vault marker");

        // achievements unlock at their targets through the new hooks
        var achEncD = SaveData.CreateNew("warrior");
        g.Data = achEncD;
        for (int ai = 0; ai < 5; ai++) Achievements.OnEvent("bounty_kill");
        for (int ai = 0; ai < 3; ai++) Achievements.OnEvent("vault_open");
        Check(Achievements.IsUnlocked("ach_bounty_5") && Achievements.IsUnlocked("ach_vault_3"),
            "bounty_kill / vault_open achievements unlock at their targets");

        // ================= world map panel info helpers =================
        bool gridOk = true;
        for (int gd = 1; gd <= WorldMap.Cols * WorldMap.Rows; gd++)
        {
            var gr = WorldMapPanel.CellRect(gd);
            var center = new Vector2(gr.Position.X + gr.Size.X * 0.5f, gr.Position.Y + gr.Size.Y * 0.5f);
            if (WorldMapPanel.DepthAt(center) != gd) gridOk = false;
            var gp = WorldMapPanel.GridPos(gd);
            if (gp.X < 0 || gp.X >= WorldMap.Cols || gp.Y < 0 || gp.Y >= WorldMap.Rows) gridOk = false;
        }
        Check(gridOk && WorldMapPanel.DepthAt(new Vector2(2, 2)) == 0,
            "world map grid geometry maps every depth to a unique cell (hover/click hit test)");

        var panelMap = new WorldMap(encSeed != 0 ? encSeed : 424242);
        panelMap.EnsureThrough(8);
        var panelData = SaveData.CreateNew("warrior");
        panelData.MaxDepth = 3;
        panelData.RegionStates = new Dictionary<int, WorldRegionSave>
        {
            [3] = new WorldRegionSave { BossDefeated = true },
        };
        g.Data = panelData;
        var info1 = WorldMapPanel.Summarize(panelMap, panelData, 1);
        var info3 = WorldMapPanel.Summarize(panelMap, panelData, 3);
        var infoU = WorldMapPanel.Summarize(panelMap, panelData, 8);
        var panelStats = WorldMapPanel.ComputeStats(panelMap, panelData);
        Check(info1.Generated && info1.Visited && info1.Name == WorldMap.RegionName(1) && info1.ExplTotal > 0
              && info3.Visited && info3.HasBoss && info3.BossDefeated && !string.IsNullOrEmpty(info3.BossName)
              && infoU.Generated && !infoU.Visited
              && panelStats.Visited == 3 && panelStats.TotalRegions == WorldMap.Cols * WorldMap.Rows
              && panelStats.BossRegions == 1 && panelStats.BossesDefeated == 1
              && panelStats.ExplDone <= panelStats.ExplTotal && panelStats.GatherTotal >= 3,
            "world map panel summarizes visited regions (name, boss, exploration) and world stats");

        // detail summary for a region with champion + vault states
        if (encSeed != 0 && encDepth > 0)
        {
            var panelMap2 = new WorldMap(encSeed);
            panelMap2.EnsureThrough(encDepth);
            var panelData2 = SaveData.CreateNew("warrior");
            panelData2.MaxDepth = encDepth;
            panelData2.RegionStates = new Dictionary<int, WorldRegionSave>
            {
                [encDepth] = new WorldRegionSave { ChampionDefeated = true, VaultOpened = true, ChestOpened = true },
            };
            g.Data = panelData2;
            var encInfo = WorldMapPanel.Summarize(panelMap2, panelData2, encDepth);
            var encStats = WorldMapPanel.ComputeStats(panelMap2, panelData2);
            var notGen = WorldMapPanel.Summarize(panelMap2, panelData2, WorldMap.Cols * WorldMap.Rows);
            Check(encInfo.Visited && !string.IsNullOrEmpty(encInfo.Name) && encInfo.HasChampion && encInfo.ChampionDefeated
                  && encInfo.HasVault && encInfo.VaultOpened && encInfo.ChestOpened && encInfo.HasChest
                  && !string.IsNullOrEmpty(encInfo.ModifierName) && encInfo.ModifierDesc != null
                  && encInfo.Npcs != null && encInfo.Npcs.Length >= 1
                  && encStats.Visited == encDepth && encStats.ChampionsTotal >= 1 && encStats.ChampionsDefeated >= 1
                  && encStats.VaultsTotal >= 1 && encStats.VaultsOpened >= 1
                  && !notGen.Generated,
                "world map panel reports modifier, champion, vault, NPCs and aggregate stats");
        }

        // restore a normal in-game state for any code after this block
        g.ShowMenu();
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
        data.Embers = 200;
        data.Potions = 4;
        data.Gems["ruby"] = 2;
        data.Gems["sapphire"] = 2;
        data.Gems["topaz"] = 1;
        data.Gems["rune_el"] = 2;
        data.Gems["rune_tir"] = 2;
        data.Gems["rune_sol"] = 1;
        var cls = DataRegistry.ClassFor(data.ClassId);
        data.Skills.Clear();
        if (cls != null && !string.IsNullOrEmpty(cls.StarterSkill)) data.Skills[cls.StarterSkill] = 3;
        foreach (var def in DataRegistry.ActiveSkills(data.ClassId))
            if (data.SkillLevel(def.Id) <= 0) data.Skills[def.Id] = 1;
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
        string setPieceId = data.ClassId switch { "mage" => "set_mage_staff", "hunter" => "set_hunter_bow", _ => "set_war_blade" };
        if (DataRegistry.UniqueMap.TryGetValue(setPieceId, out var setPieceDef)) data.Inventory.Add(ItemGenerator.MakeUnique(setPieceDef, rng));
        string giveWeapon = data.ClassId switch { "mage" => "apprentice_wand", "hunter" => "long_bow", _ => "sword_long" };
        if (!DataRegistry.Bases.ContainsKey(giveWeapon)) giveWeapon = "sword_short";
        if (DataRegistry.Bases.TryGetValue(giveWeapon, out var gb) && gb.ReqLevel <= 6)
            data.Equipment["weapon"] = ItemGenerator.Create(giveWeapon, 5, ItemRarity.Rare, rng);
        else
            data.Equipment["weapon"] = ItemGenerator.Create("sword_short", 5, ItemRarity.Rare, rng);
        data.Equipment["armor"] = ItemGenerator.Create("armor_leather", 4, ItemRarity.Magic, rng);
        data.Equipment["boots"] = ItemGenerator.Create("boots_leather", 4, ItemRarity.Normal, rng);
        data.Equipment["belt"] = ItemGenerator.Create("belt_sash", 4, ItemRarity.Normal, rng);
        if (Game.I.Level != null && Game.I.Level.Player != null) Game.I.Level.Player.RecalcStats(full: true);
        Game.I.SyncCodexFromSave();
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
            if (d < 180f)
            {
                foreach (var def in DataRegistry.ActiveSkills(Game.I.Data.ClassId))
                {
                    int idx = DataRegistry.SkillIndexMap.TryGetValue(def.Id, out int gi) ? gi : -1;
                    if (idx < 0 || Game.I.Data.SkillLevel(def.Id) <= 0) continue;
                    if (p.SkillCooldown(idx) > 0f) continue;
                    float cost = def.MpCost * (1f + (p.Stats?.ManaCostPct ?? 0f) / 100f);
                    if (p.Mp < cost) continue;
                    if (def.Effect == "teleport" && d < 100f) continue;
                    if (def.Kind == "summon" && d > 150f) continue;
                    if (def.Effect == "ground_aoe" || def.Effect == "projectile" || def.Effect == "beam" || d < 110f)
                    {
                        p.TryCastSkill(idx, e.Position);
                        break;
                    }
                }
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

    private static ulong RegionFingerprint(DungeonMap m)
    {
        ulong h = 1469598103934665603UL;
        void Mix(long v) { unchecked { h ^= (ulong)v; h *= 1099511628211UL; } }
        void MixStr(string s) { if (s != null) foreach (char ch in s) Mix(ch); }
        Mix(m.W); Mix(m.H);
        for (int y = 0; y < m.H; y++) for (int x = 0; x < m.W; x++) Mix(m.Tiles[x, y]);
        Mix(m.StartCell.X); Mix(m.StartCell.Y);
        Mix(m.StairsCell.X); Mix(m.StairsCell.Y);
        Mix(m.BossFloor ? 1 : 0);
        Mix(m.ChestCell?.X ?? -1); Mix(m.ChestCell?.Y ?? -1);
        Mix(m.ShrineCell?.X ?? -1); Mix(m.ShrineCell?.Y ?? -1);
        Mix(m.BossCell?.X ?? -1); Mix(m.BossCell?.Y ?? -1);
        Mix(m.AltarCell?.X ?? -1); Mix(m.AltarCell?.Y ?? -1);
        Mix(m.CampfireCell?.X ?? -1); Mix(m.CampfireCell?.Y ?? -1);
        Mix(m.NpcCell?.X ?? -1); Mix(m.NpcCell?.Y ?? -1);
        Mix(m.NpcCell2?.X ?? -1); Mix(m.NpcCell2?.Y ?? -1);
        Mix(m.Rooms.Count);
        foreach (var r in m.Rooms) { Mix(r.X); Mix(r.Y); Mix(r.W); Mix(r.H); MixStr(r.Kind); }
        Mix(m.Torches.Count);
        foreach (var t in m.Torches) { Mix(t.X); Mix(t.Y); }
        Mix(m.Spawns.Count);
        foreach (var sp in m.Spawns) { Mix(sp.Cell.X); Mix(sp.Cell.Y); Mix(sp.Elite ? 1 : 0); MixStr(sp.MonsterId); }
        MixStr(m.ModifierId);
        return h;
    }
}
