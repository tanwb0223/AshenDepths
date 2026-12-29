using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace AshenDepths;

/// <summary>Autoload: persistent game state, save/load, scene flow.</summary>
public partial class Game : Node
{
    public static Game I;

    public SaveData Data = new();
    public Main Root;
    public GameUi Ui;
    public Level Level;
    public bool InGame;
    /// <summary>Difficulty chosen in the main-menu difficulty panel for the next new game.</summary>
    public string NewGameDifficulty = "normal";
    private float _autosaveTimer;
    private bool _enterPending;
    private int _pendingDepth;

    // ---- Boss Rush mode (试炼塔) ----
    public bool InBossRush { get; private set; }
    public int RushWave { get; private set; }
    public float RushTime { get; private set; }
    private string _rushSnapshot;
    private int _rushSeed;
    private float _rushNextDelay;
    private static readonly string[] RushBossCycle = { "warden", "butcher", "overlord", "ash_sovereign", "frost_sovereign", "void_herald" };

    /// <summary>Boss fought on a given 1-based wave of Boss Rush (cycles through all six bosses).</summary>
    public static string RushBossForWave(int wave)
        => RushBossCycle[((Math.Max(1, wave) - 1) % RushBossCycle.Length)];

    /// <summary>Monster level used for wave scaling (10, 13, 16, ...).</summary>
    public static int RushMlvl(int wave) => 10 + (Math.Max(0, wave) - 1) * 3;

    private static readonly JsonSerializerOptions SaveOpts = new()
    {
        IncludeFields = true,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always;
        GetTree().AutoAcceptQuit = false;
        GameSettings.Load();
        GameSettings.ApplyWindow();
        if (SmokeMode) ActiveSlot = 0;
        else
        {
            ActiveSlot = Mathf.Clamp(GameSettings.LastSlot, 0, SlotCount - 1);
            if (!SlotHasSave(ActiveSlot))
                for (int s = 0; s < SlotCount; s++)
                    if (SlotHasSave(s)) { ActiveSlot = s; break; }
        }
        DataRegistry.EnsureLoaded();
        GameSettings.ValidateSkillKeys();
        UiKit.Init();
    }

    public override void _Process(double delta)
    {
        if (!InGame) return;
        if (InBossRush)
        {
            if (!GetTree().Paused)
            {
                RushTime += (float)delta;
                if (_rushNextDelay > 0f)
                {
                    _rushNextDelay -= (float)delta;
                    if (_rushNextDelay <= 0f) EnterRushWave();
                }
            }
            return;
        }
        _autosaveTimer += (float)delta;
        if (_autosaveTimer >= 20f)
        {
            _autosaveTimer = 0f;
            if (!GetTree().Paused) Save();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            QuitGame();
        }
        else if (what == NotificationExitTree)
        {
            UiKit.ClearCaches();
        }
    }

    private bool _quitting;

    /// <summary>Graceful shutdown: saves if in a run, releases audio/resources, then quits.</summary>
    public async void QuitGame(bool save = true, int exitCode = 0)
    {
        if (_quitting) return;
        _quitting = true;
        if (save && InGame) Save();
        // Stop gameplay before shutting audio down: otherwise SFX triggered during the
        // wait below would reload streams and leak at exit.
        InGame = false;
        if (IsInsideTree()) GetTree().Paused = true;
        AudioManager.I?.Shutdown();
        // Give the audio server a couple of frames to drop its playback references
        // before tearing the tree down, otherwise Godot reports leaked streams on exit.
        if (IsInsideTree())
        {
            // Give the audio server a couple of mix cycles to drop its playback references
            // before tearing the tree down, otherwise Godot reports leaked streams on exit.
            // Give the audio server a few mix cycles to release playback references
            // (0.5s is enough even when SFX were triggered in the final frame).
            // Give the audio server a couple of mix cycles to drop playback references.
            await ToSignal(GetTree().CreateTimer(0.5f, true, false, true), SceneTreeTimer.SignalName.Timeout);
        }
        UiKit.ClearCaches();
        if (IsInsideTree()) GetTree().Quit(exitCode);
    }

    public void Boot(Main main)
    {
        Root = main;
        Ui = new GameUi { Name = "Ui" };
        Root.AddChild(Ui);
        Ui.Build();
        ShowMenu();
    }

    public bool HasSave() => Godot.FileAccess.FileExists(ActiveSavePath);

    public void ShowMenu()
    {
        FreeLevel();
        InGame = false;
        Ui.ShowMenu(HasSave());
        AudioManager.I?.PlayMusic("title");
    }

    public void StartNewGame(string classId = "warrior")
    {
        InBossRush = false;
        // Difficulty unlocks belong to the character slot being written: a brand-new character
        // (empty slot) can only start on normal, while replacing a character that already
        // cleared normal/nightmare keeps those unlocks and may start on the higher difficulty.
        SaveData previous = PeekSlot(ActiveSlot);
        Data = SaveData.CreateNew(classId);
        if (previous?.UnlockedDifficulties != null)
            foreach (var ud in previous.UnlockedDifficulties)
                if (DataRegistry.DifficultyMap.ContainsKey(ud) && !Data.UnlockedDifficulties.Contains(ud))
                    Data.UnlockedDifficulties.Add(ud);
        if (!Data.UnlockedDifficulties.Contains("normal")) Data.UnlockedDifficulties.Insert(0, "normal");
        string wantDiff = string.IsNullOrEmpty(NewGameDifficulty) ? "normal" : NewGameDifficulty;
        if (!DataRegistry.DifficultyMap.ContainsKey(wantDiff) || !Data.UnlockedDifficulties.Contains(wantDiff)) wantDiff = "normal";
        Data.Difficulty = wantDiff;
        Story.OnNewGame();
        SyncCodexFromSave();
        Data.FloorSeed = new Random().Next(1, 999999);
        InGame = true;
        _autosaveTimer = 0f;
        GetTree().Paused = false;
        Ui.HideMenu();
        EnterFloor(1);
        Save();
        var cls = DataRegistry.ClassFor(Data.ClassId);
        Ui.Hud.AddMessage($"欢迎来到灰烬深渊 · {cls?.Name}！击败深处的守望者！", new Color("#ffd84a"));
        Ui.Hud.AddMessage("WASD 或 鼠标左键 移动 · 点击敌人攻击", new Color("#9a96ac"));
    }

    public void ContinueGame(string difficultyOverride = null)
    {
        SaveData loaded;
        try
        {
            loaded = Load();
        }
        catch (Exception e)
        {
            GD.PrintErr("Load failed: " + e.Message);
            // Never replace an unreadable save with a fresh character (autosave would overwrite it).
            Notify("存档读取失败，已返回主菜单（存档文件未被修改）", UiKit.Red);
            if (InGame) { InGame = false; ShowMenu(); }
            return;
        }
        Data = loaded;
        if (!string.IsNullOrEmpty(difficultyOverride) && DataRegistry.DifficultyMap.ContainsKey(difficultyOverride)
            && Data.UnlockedDifficulties != null && Data.UnlockedDifficulties.Contains(difficultyOverride))
            Data.Difficulty = difficultyOverride;
        Story.OnLoad();
        SyncCodexFromSave();
        InGame = true;
        _autosaveTimer = 0f;
        GetTree().Paused = false;
        Ui.HideMenu();
        EnterFloor(Data.Depth);
        if (Data.Hp <= 0f)
        {
            // loaded saves without persisted vitals start the floor at full health
            Data.Hp = -1f;
            Data.Mp = -1f;
        }
        Ui.Hud.AddMessage($"继续旅程 · 第 {Data.Depth} 层", new Color("#ffd84a"));
    }

    /// <summary>Backfills codex unlocks from existing save state (skills / inventory / equipment).</summary>
    public void SyncCodexFromSave()
    {
        if (Data == null) return;
        foreach (var kv in Data.Skills) if (kv.Value > 0) Codex.OnSkillLearned(kv.Key);
        foreach (var it in Data.Inventory) { if (it != null) { Codex.OnItemObtained(it); if (!string.IsNullOrEmpty(it.RunewordId)) Codex.OnRunewordSeen(it.RunewordId); } }
        foreach (var it in Data.EquippedItems()) { if (it != null) { Codex.OnItemObtained(it); if (!string.IsNullOrEmpty(it.RunewordId)) Codex.OnRunewordSeen(it.RunewordId); } }
        foreach (var kv in Data.Gems) if (kv.Value > 0) Codex.OnGemObtained(kv.Key);
        Achievements.RefreshDerived();
        Achievements.RefreshCodex();
    }

    /// <summary>Captures the live player's vitals into the save data so floors keep current HP/MP.</summary>
    private void CaptureVitals()
    {
        if (Level != null && IsInstanceValid(Level) && Level.Player != null && IsInstanceValid(Level.Player) && !Level.Player.Dead)
        {
            Data.Hp = Level.Player.Hp;
            Data.Mp = Level.Player.Mp;
            if (!Level.BossRushMode)
            {
                Data.WorldX = Level.Player.Position.X;
                Data.WorldY = Level.Player.Position.Y;
            }
        }
    }

    /// <summary>
    /// Moves the hero to a region of the single persistent world. When a world Level already exists,
    /// this reuses it (no reload, no tile rebuild); only the first entry creates the Level.
    /// </summary>
    public void EnterFloor(int depth)
    {
        CaptureVitals();
        if (Data.FloorSeed == 0) Data.FloorSeed = new Random().Next(1, 999999);
        depth = Mathf.Clamp(depth, 1, WorldMap.Cols * WorldMap.Rows);
        var existing = Level != null && IsInstanceValid(Level) && !Level.BossRushMode ? Level : null;
        if (existing != null)
        {
            if (existing.Player != null && IsInstanceValid(existing.Player) && existing.Player.Dead)
                existing.Player.Revive();
            existing.MoveToRegion(depth);
            return;
        }
        FreeLevel();
        Data.Depth = depth;
        Data.MaxDepth = Math.Max(Data.MaxDepth, depth);
        Data.LifetimeMaxDepth = Math.Max(Data.LifetimeMaxDepth, depth);
        _autosaveTimer = 0f;
        GetTree().Paused = false;
        var level = new Level { Depth = depth, Seed = Data.FloorSeed, Name = "Level" };
        Root.AddChild(level);
        Level = level;
        // The saved world position can resolve to a different region than the requested depth
        // (e.g. a v8 save whose WorldX/WorldY were edited/desynced): reconcile the records and all
        // depth-driven hooks (story, milestones, achievements) with the actual region entered.
        depth = level.Depth;
        Data.Depth = depth;
        Data.MaxDepth = Math.Max(Data.MaxDepth, depth);
        Data.LifetimeMaxDepth = Math.Max(Data.LifetimeMaxDepth, depth);
        // restore persisted vitals (<= 0 means "spawn at full")
        if (Data.Hp > 0f && level.Player != null && IsInstanceValid(level.Player))
            level.Player.Hp = Mathf.Clamp(Data.Hp, 1f, level.Player.MaxHp);
        if (Data.Mp > 0f && level.Player != null && IsInstanceValid(level.Player))
            level.Player.Mp = Mathf.Clamp(Data.Mp, 0f, level.Player.MaxMp);
        Ui.BindLevel(level);
        AudioManager.I?.PlayMusic(level.IsBossFloor ? "boss" : "dungeon");
        Story.OnFloorEntered(depth);
        HeroSprite.RefreshAppearances(Data);
        ApplyEndlessMilestone(depth);
        if (level.Modifier != null)
            Ui.Hud.AddMessage($"环境词缀：{level.Modifier.Name} — {level.Modifier.Desc}", Color.FromHtml(string.IsNullOrEmpty(level.Modifier.Color) ? "#c8a860" : level.Modifier.Color));
        Achievements.RefreshDerived();
        MaybeResumeEnding(level);
    }

    /// <summary>
    /// Safety net for the final ending: if the depth-15 boss is dead (mq5 ready) but the ending
    /// choice never completed (e.g. the player left before the 1.2s timer fired, or reloaded a save
    /// from that moment), offer the ending dialogue again on entering floor 15+.
    /// </summary>
    public bool TryResumeEnding()
    {
        if (Data == null || Data.EndingSeen) return false;
        if (Level == null || !IsInstanceValid(Level) || Level.Depth < 15) return false;
        if (Story.QuestState("mq5") != "ready") return false;
        if (Ui == null || (Ui.Dialogue != null && Ui.Dialogue.Visible)) return false;
        Ui.BeginAutoDialogue("ending_intro_1", "moen", null, lockClose: true);
        return Ui.Dialogue != null && Ui.Dialogue.Visible;
    }

    public void MaybeResumeEnding(Level level)
    {
        if (Data == null || Data.EndingSeen || level == null || level.Depth < 15) return;
        if (Story.QuestState("mq5") != "ready") return;
        GetTree().CreateTimer(0.6f, true, false, true).Timeout += () => { TryResumeEnding(); };
    }

    public static int EndlessMilestoneTier(int depth)
    {
        if (depth < 16 || (depth - 16) % 3 != 0) return 0;
        return (depth - 16) / 3 + 1;
    }

    /// <summary>
    /// Endless-depth rewards: every 3 floors beyond the main story (16, 19, 22, ...) grants
    /// escalating gold, embers, a potion and a skill point, plus a rare/unique roll.
    /// Each tier is granted at most once per run: rebuilding the same floor (death retry,
    /// loading a save, switching difficulty from the pause menu) must not re-award it.
    /// </summary>
    public void ApplyEndlessMilestone(int depth)
    {
        int tier = EndlessMilestoneTier(depth);
        if (tier <= 0) return;
        if (tier < 1) tier = 1;
        Data.EndlessMilestones ??= new List<int>();
        if (Data.EndlessMilestones.Contains(tier)) return;
        Data.EndlessMilestones.Add(tier);
        int gold = 60 + tier * 45;
        int embers = 10 + tier * 6;
        Data.Gold += gold;
        Data.Embers += embers;
        if (Data.Potions < SaveData.MaxPotions) Data.Potions++;
        Data.SkillPoints += 1;
        AudioManager.I?.PlaySfx("levelup", -6f, 0.05f);
        Ui.Hud.AddMessage($"深渊回响 · 第 {depth} 层：金币 +{gold}  灰烬 +{embers}  技能点 +1", new Color("#ffd84a"));
        if (Level != null && IsInstanceValid(Level) && Level.Player != null)
        {
            var rng = new Rng(Data.FloorSeed * 31 + depth * 97 + 13);
            var drop = ItemGenerator.RandomDrop(Math.Min(40, depth + 2), rng, 40f + depth * 3f, depth % 3 == 0, Data.ClassId);
            if (drop != null)
            {
                if (Data.Inventory.Count < SaveData.InventorySize)
                {
                    Data.Inventory.Add(drop);
                    Codex.OnItemObtained(drop);
                    DropStats.OnItemObtained(drop, "endless_milestone");
                    Ui.Hud.AddMessage($"深渊赐予：{drop.DisplayName}", drop.RarityColor);
                }
                else
                {
                    Level.DropItem(Level.Player.Position + new Vector2(22, 0), drop);
                }
            }
        }
    }

    /// <summary>Defers a floor change to the end of the frame so the caller (old Level/Player) finishes cleanly.</summary>
    private void DeferredEnterFloor(int depth)
    {
        _pendingDepth = depth;
        if (_enterPending) return;
        _enterPending = true;
        CallDeferred(nameof(ApplyPendingFloor));
    }

    private void ApplyPendingFloor()
    {
        _enterPending = false;
        if (!InGame) return;
        EnterFloor(_pendingDepth);
    }

    /// <summary>Advances to the next region of the same world (dev/test helper; gameplay walks freely).</summary>
    public void Descend()
    {
        int cur = Level != null && IsInstanceValid(Level) && !Level.BossRushMode ? Level.Depth : Data.Depth;
        int next = Mathf.Clamp(cur + 1, 1, WorldMap.Cols * WorldMap.Rows);
        CaptureVitals();
        Data.Depth = next;
        Data.MaxDepth = Math.Max(Data.MaxDepth, next);
        Data.LifetimeMaxDepth = Math.Max(Data.LifetimeMaxDepth, next);
        Save();
        EnterFloor(next);
        Ui.Hud.AddMessage($"你深入到了第 {next} 层 · {WorldMap.RegionName(next)}。", new Color("#ffd84a"));
        if (next % 3 == 0)
            Ui.Hud.AddMessage("空气中弥漫着危险的气息……", new Color("#e85a4a"));
    }

    // ------------------------------------------------------------------ Boss Rush (试炼塔)

    /// <summary>Starts Boss Rush using a snapshot of the current save; the main save is restored when the run ends.</summary>
    public void StartBossRush()
    {
        if (InBossRush) return;
        if (!InGame)
        {
            // Prefer an existing character over an empty active slot so rush never invents a save.
            if (!HasSave())
            {
                int occ = FirstOccupiedSlot();
                if (occ >= 0) SelectSlot(occ);
            }
            if (HasSave())
            {
                try { Data = Load(); } catch { Data = SaveData.CreateNew(); }
            }
            else Data = SaveData.CreateNew(Data?.ClassId ?? "warrior");
        }
        if (Data == null) Data = SaveData.CreateNew();
        // Capture live world position / vitals into the save before snapshotting so an in-game
        // Boss Rush restore returns the hero to the exact world spot instead of the last region entry.
        if (InGame && Level != null && IsInstanceValid(Level) && !Level.BossRushMode)
            CaptureVitals();
        _rushSnapshot = JsonSerializer.Serialize(Data, SaveOpts);
        InBossRush = true;
        RushWave = 0;
        RushTime = 0f;
        _rushNextDelay = 0f;
        _rushSeed = new Random().Next(1, 999999);
        Data.Hp = -1f;
        Data.Mp = -1f;
        GetTree().Paused = false;
        InGame = true;
        Ui.HideMenu();
        Ui.CloseAllPanels();
        _autosaveTimer = 0f;
        AudioManager.I?.PlayMusic("boss");
        // Free the world level BEFORE EnterRushWave: its CaptureVitals would otherwise copy the
        // old world hero's HP/MP back into Data, making wave 1 start at the world's current HP
        // instead of full and polluting the rush snapshot isolation.
        FreeLevel();
        EnterRushWave();
    }

    private void EnterRushWave()
    {
        if (!InBossRush) return;
        CaptureVitals();
        FreeLevel();
        RushWave++;
        Data.Depth = RushMlvl(RushWave);
        Data.FloorSeed = _rushSeed + RushWave * 131;
        var level = new Level { Depth = Data.Depth, Seed = Data.FloorSeed, Name = "Level", BossRushMode = true, RushWave = RushWave };
        Root.AddChild(level);
        Level = level;
        if (Data.Hp > 0f && level.Player != null && IsInstanceValid(level.Player))
            level.Player.Hp = Mathf.Clamp(Data.Hp, 1f, level.Player.MaxHp);
        if (Data.Mp > 0f && level.Player != null && IsInstanceValid(level.Player))
            level.Player.Mp = Mathf.Clamp(Data.Mp, 0f, level.Player.MaxMp);
        Ui.BindLevel(level);
        Achievements.OnValue("rush_best", RushWave);
        Ui.Hud.AddMessage($"试炼塔 · 第 {RushWave} 波：{DataRegistry.Monsters[level.RushBossId]?.Name ?? "首领"}", new Color("#ffd84a"));
    }

    public void OnBossRushBossKilled(Enemy e)
    {
        if (!InBossRush || Level == null) return;
        var p = Level.Player;
        if (p != null && IsInstanceValid(p) && !p.Dead)
        {
            p.Hp = Mathf.Min(p.MaxHp, p.Hp + p.MaxHp * 0.3f);
            p.Mp = Mathf.Min(p.MaxMp, p.Mp + p.MaxMp * 0.3f);
            p.ClearStatuses();
            Data.Hp = p.Hp;
            Data.Mp = p.Mp;
        }
        Achievements.OnValue("rush_best", RushWave);
        AudioManager.I?.PlaySfx("levelup", -4f, 0.04f);
        // every 2nd wave also grants a charm
        if (RushWave % 2 == 0)
        {
            var charm = ItemGenerator.RandomCharm(RushMlvl(RushWave), new Rng(_rushSeed + RushWave * 53), rare: RushWave >= 6);
            if (charm != null)
            {
                if (Data.Inventory.Count < SaveData.InventorySize)
                {
                    Data.Inventory.Add(charm);
                    Codex.OnItemObtained(charm);
                    DropStats.OnItemObtained(charm, "boss_rush");
                    Ui.Hud.AddMessage($"试炼塔奖励护符：{charm.DisplayName}", charm.RarityColor);
                }
                else if (Level != null) Level.DropItem(Level.Player.Position + new Vector2(16, 0), charm);
            }
        }
        Ui.Hud.AddMessage($"第 {RushWave} 波清除！恢复 30% 生命/法力，准备迎接下一位首领……", new Color("#ffd84a"));
        var choices = Relics.PickChoices(Data, 2, RushWave * 37 + 11);
        if (choices.Count > 0 && Ui != null)
        {
            _rushNextDelay = 0f; // wait for the relic choice before the next wave
            Ui.OpenRelicChoice(choices, () => { if (InBossRush) _rushNextDelay = 1.2f; });
        }
        else _rushNextDelay = 1.4f;
    }

    /// <summary>Ends Boss Rush: restores the main save snapshot and merges records, rewards and earned achievements.</summary>
    public void EndBossRush()
    {
        if (!InBossRush) return;
        var rushData = Data;
        int wave = RushWave;
        float time = RushTime;
        InBossRush = false;
        _rushNextDelay = 0f;
        FreeLevel();
        SaveData main = null;
        try { if (!string.IsNullOrEmpty(_rushSnapshot)) main = JsonSerializer.Deserialize<SaveData>(_rushSnapshot, SaveOpts); } catch { }
        if (main == null) main = rushData;
        Data = main;
        // merge progress first, then unlock newly earned achievements on the restored save (grants their rewards once)
        if (rushData != null)
        {
            Data.AchievementProgress ??= new Dictionary<string, int>();
            if (rushData.AchievementProgress != null)
                foreach (var kv in rushData.AchievementProgress)
                {
                    if (!DataRegistry.AchievementMap.ContainsKey(kv.Key)) continue;
                    if (!Data.AchievementProgress.TryGetValue(kv.Key, out int cur) || kv.Value > cur)
                        Data.AchievementProgress[kv.Key] = kv.Value;
                }
            Data.Achievements ??= new List<string>();
            if (rushData.Achievements != null)
                foreach (var id in rushData.Achievements)
                    if (DataRegistry.AchievementMap.ContainsKey(id) && !Data.Achievements.Contains(id))
                        Achievements.Unlock(id);
            // codex / drop statistics / relic collection earned in the tower are permanent:
            // merge them back into the restored main save (the run itself stays snapshot-isolated).
            Data.SeenMonsters ??= new List<string>();
            Data.SeenBases ??= new List<string>();
            Data.SeenUniques ??= new List<string>();
            Data.SeenSkills ??= new List<string>();
            Data.SeenGems ??= new List<string>();
            Data.SeenRunewords ??= new List<string>();
            Data.SeenRelics ??= new List<string>();
            Data.DropCounts ??= new Dictionary<string, int>();
            Data.RarityCounts ??= new Dictionary<string, int>();
            MergeStringSet(Data.SeenMonsters, rushData.SeenMonsters);
            MergeStringSet(Data.SeenBases, rushData.SeenBases);
            MergeStringSet(Data.SeenUniques, rushData.SeenUniques);
            MergeStringSet(Data.SeenSkills, rushData.SeenSkills);
            MergeStringSet(Data.SeenGems, rushData.SeenGems);
            MergeStringSet(Data.SeenRunewords, rushData.SeenRunewords);
            MergeStringSet(Data.SeenRelics, rushData.SeenRelics);
            // rush counts start from the same snapshot, so taking the max keeps the tower's extra drops
            // without double-counting what was already in the main save.
            MergeCountMap(Data.DropCounts, rushData.DropCounts, 999999);
            MergeCountMap(Data.RarityCounts, rushData.RarityCounts, 999999);
            if (rushData.DropFirstDepth != null)
            {
                Data.DropFirstDepth ??= new Dictionary<string, int>();
                foreach (var kv in rushData.DropFirstDepth)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value <= 0) continue;
                    if (!Data.DropFirstDepth.TryGetValue(kv.Key, out int cur) || cur <= 0 || kv.Value < cur)
                        Data.DropFirstDepth[kv.Key] = Math.Min(kv.Value, 9999);
                }
            }
            // codex counters (monster/base/unique/set) may now be complete -> re-evaluate achievements
            Achievements.RefreshCodex();
        }
        // Returning from the tower ends the run: held relics must be cleared in the restored
        // save BEFORE persisting, otherwise continuing that character brings them back.
        Relics.ClearHeld(Data);
        bool newRecord = wave > Data.RushBestWave;
        if (newRecord) Data.RushBestWave = wave;
        if (wave > 0 && (Data.RushBestTime <= 0f || time < Data.RushBestTime)) Data.RushBestTime = time;
        int rewardEmbers = wave * 4;
        if (rewardEmbers > 0) Data.Embers += rewardEmbers;
        Data.Hp = -1f;
        Data.Mp = -1f;
        _rushSnapshot = null;
        if (InGame) Save();
        if (wave > 0)
            Notify($"试炼塔结束：第 {wave} 波 · 用时 {time:0.0} 秒{(newRecord ? "（新纪录！）" : "")} · 余烬 +{rewardEmbers}", new Color("#c58cff"));
    }

    private static void MergeStringSet(List<string> target, List<string> source)
    {
        if (source == null) return;
        target ??= new List<string>();
        foreach (var id in source)
            if (!string.IsNullOrEmpty(id) && !target.Contains(id)) target.Add(id);
    }

    private static void MergeCountMap(Dictionary<string, int> target, Dictionary<string, int> source, int cap)
    {
        if (target == null || source == null) return;
        foreach (var kv in source)
        {
            if (string.IsNullOrEmpty(kv.Key) || kv.Value <= 0) continue;
            int cur = target.TryGetValue(kv.Key, out int v) ? v : 0;
            target[kv.Key] = Math.Min(cap, Math.Max(cur, kv.Value));
        }
    }

    /// <summary>
    /// Prestige (转生): resets level/exp/attributes/skills/equipment/inventory/depth/chapter while
    /// keeping prestige count, paragon points, codex, achievements, records, difficulty unlocks and gold/embers stash.
    /// </summary>
    public void PrestigeReset()
    {
        if (InBossRush) { Notify("试炼塔中无法转生", UiKit.Red); return; }
        if (Data == null || !Data.CanPrestige) { Notify("尚未满足转生条件（通关或到达 20 层且等级 ≥ 20）", UiKit.Red); return; }
        int gain = SaveData.PrestigeParagonGain(Data.Level, Data.LifetimeMaxDepth, Data.Prestige);
        int keptGold = Data.Gold;
        int keptEmbers = Data.Embers;
        var cls = DataRegistry.ClassFor(Data.ClassId) ?? DataRegistry.Classes[0];
        var fresh = SaveData.CreateNew(cls.Id);
        // preserve meta-progression
        fresh.Prestige = Data.Prestige + 1;
        fresh.ParagonPoints = Data.ParagonPoints + gain;
        fresh.LifetimeMaxDepth = Data.LifetimeMaxDepth;
        fresh.MaxDepth = 1;
        fresh.Achievements = Data.Achievements;
        fresh.AchievementProgress = Data.AchievementProgress;
        fresh.SeenMonsters = Data.SeenMonsters; fresh.SeenBases = Data.SeenBases; fresh.SeenUniques = Data.SeenUniques;
        fresh.SeenSkills = Data.SeenSkills; fresh.SeenGems = Data.SeenGems; fresh.SeenRunewords = Data.SeenRunewords;
        fresh.SeenRelics = Data.SeenRelics;
        fresh.DropCounts = Data.DropCounts; fresh.DropFirstDepth = Data.DropFirstDepth; fresh.RarityCounts = Data.RarityCounts;
        fresh.UnlockedDifficulties = Data.UnlockedDifficulties;
        fresh.Difficulty = Data.Difficulty;
        fresh.RushBestWave = Data.RushBestWave;
        fresh.RushBestTime = Data.RushBestTime;
        fresh.EndingSeen = Data.EndingSeen;
        fresh.UnlockedEndless = Data.UnlockedEndless;
        // capture before OnNewGame mutates the same instance
        bool keptEndingSeen = fresh.EndingSeen;
        bool keptUnlockedEndless = fresh.UnlockedEndless;
        // appearance (幻化) is permanent meta-progression: keep unlocked themes and the selected one
        fresh.UnlockedAppearances = Data.UnlockedAppearances;
        fresh.Appearance = Data.Appearance;
        fresh.Kills = Data.Kills;
        fresh.PlayTime = Data.PlayTime;
        fresh.Gold = keptGold;
        fresh.Embers = keptEmbers;
        fresh.Potions = 3;
        Data = fresh;
        Story.OnNewGame();
        // Story.OnNewGame resets the story flags for a fresh run; prestige keeps the clear markers
        // (ending seen / endless unlocked), otherwise the ending would replay and the next
        // prestige requirement would be lost.
        Data.EndingSeen = keptEndingSeen;
        Data.UnlockedEndless = keptUnlockedEndless;
        SyncCodexFromSave();
        Data.FloorSeed = new Random().Next(1, 999999);
        Data.WorldX = 0f;
        Data.WorldY = 0f;
        Data.RegionStates = new Dictionary<int, WorldRegionSave>();
        InGame = true;
        GetTree().Paused = false;
        Ui.CloseAllPanels();
        // The old Level still belongs to the pre-prestige world/seed and pre-prestige stats:
        // free it so EnterFloor builds a fresh open world with the new seed and level-1 hero.
        _enterPending = false;
        FreeLevel();
        EnterFloor(1);
        // unlock the prestige achievements before the post-reset save so they persist immediately
        Achievements.OnValue("prestige", Data.Prestige);
        Save();
        Notify($"转生成功！第 {Data.Prestige} 次转生 · 获得 {gain} 点巅峰点（每点：伤害/生命/寻宝 +2%）", UiKit.Gold);
        Ui.Hud.AddMessage($"转生完成 · 巅峰点 {Data.ParagonPoints}（伤害/生命/寻宝 +{Data.ParagonPoints * 2}%）", UiKit.Gold);
    }

    public void RetryFloor()
    {
        Ui.HideDeath();
        // death retry always restores full vitals
        Data.Hp = -1f;
        Data.Mp = -1f;
        if (InBossRush)
        {
            RushWave = 0;
            RushTime = 0f;
            _rushNextDelay = 0f;
            EnterRushWave();
            return;
        }
        if (Level != null && IsInstanceValid(Level) && !Level.BossRushMode)
        {
            if (Level.Player != null && IsInstanceValid(Level.Player)) Level.Player.Revive();
            Level.ResetRegionForRetry(Mathf.Clamp(Data.Depth, 1, WorldMap.Cols * WorldMap.Rows));
        }
        EnterFloor(Data.Depth);
    }

    public void FreeLevel()
    {
        if (Level != null && IsInstanceValid(Level)) Level.QueueFree();
        Level = null;
    }

    public void OnPlayerDied()
    {
        // Death clears persisted vitals so continuing / retrying starts at full health.
        Data.Hp = -1f;
        Data.Mp = -1f;
        Relics.ClearHeld(Data);
        AudioManager.I?.PlaySfx("player_die");
        Ui.ShowDeath();
    }

    public void BackToMenu(bool save)
    {
        if (InBossRush)
        {
            EndBossRush();
            Relics.ClearHeld(Data);
            GetTree().Paused = false;
            Ui.HideDeath();
            Ui.CloseAllPanels();
            _enterPending = false;
            ShowMenu();
            return;
        }
        // Clear run-scoped relics BEFORE saving so returning to the menu really ends the run
        // (saving first wrote the relics to disk and ContinueGame restored them).
        Relics.ClearHeld(Data);
        if (save && InGame) Save();
        GetTree().Paused = false;
        Ui.HideDeath();
        Ui.CloseAllPanels();
        _enterPending = false;
        ShowMenu();
    }

    private static readonly bool SmokeMode = Array.IndexOf(OS.GetCmdlineArgs(), "--smoke") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke") >= 0;
    /// <summary>Number of character save slots (slot 0 keeps the legacy save.json path).</summary>
    public const int SlotCount = 3;
    public int ActiveSlot { get; private set; } = 0;

    private static string SlotSavePath(int slot)
    {
        slot = Mathf.Clamp(slot, 0, SlotCount - 1);
        if (SmokeMode) return slot == 0 ? "user://save.smoke.json" : $"user://save.smoke{slot + 1}.json";
        return slot == 0 ? "user://save.json" : $"user://save_slot{slot + 1}.json";
    }

    private string ActiveSavePath => SlotSavePath(ActiveSlot);
    private string ActiveSaveTmpPath => ActiveSavePath + ".tmp";

    public bool SlotHasSave(int slot) => Godot.FileAccess.FileExists(SlotSavePath(slot));

    /// <summary>True when at least one character slot has a save file.</summary>
    public bool HasAnySave()
    {
        for (int s = 0; s < SlotCount; s++) if (SlotHasSave(s)) return true;
        return false;
    }

    /// <summary>Index of the first empty character slot, or -1 when every slot is occupied.</summary>
    public int FirstEmptySlot()
    {
        for (int s = 0; s < SlotCount; s++) if (!SlotHasSave(s)) return s;
        return -1;
    }

    /// <summary>Index of the first occupied character slot, or -1 when there are no saves at all.</summary>
    public int FirstOccupiedSlot()
    {
        for (int s = 0; s < SlotCount; s++) if (SlotHasSave(s)) return s;
        return -1;
    }

    /// <summary>Switches the active character slot (persisted in settings). Does not load the save by itself.</summary>
    public void SelectSlot(int slot)
    {
        ActiveSlot = Mathf.Clamp(slot, 0, SlotCount - 1);
        GameSettings.LastSlot = ActiveSlot;
        if (!SmokeMode) GameSettings.Save();
    }

    /// <summary>Loads a specific slot without switching the active slot (used for menu previews).</summary>
    public SaveData PeekSlot(int slot)
    {
        if (!SlotHasSave(slot)) return null;
        try { return LoadSlot(slot); } catch { return null; }
    }

    public bool DeleteSlot(int slot)
    {
        slot = Mathf.Clamp(slot, 0, SlotCount - 1);
        bool removed = false;
        var dir = DirAccess.Open("user://");
        if (dir == null) return false;
        string path = SlotSavePath(slot);
        string name = path.Substring("user://".Length);
        if (Godot.FileAccess.FileExists(path) && dir.Remove(name) == Error.Ok) removed = true;
        if (Godot.FileAccess.FileExists(path + ".tmp")) dir.Remove(name + ".tmp");
        return removed;
    }

    public void Save()
    {
        if (!InGame || InBossRush) return;
        try
        {
            CaptureVitals();
            Data.Version = SaveVersion;
            string json = JsonSerializer.Serialize(Data, SaveOpts);
            // Write to a temp file first, then atomically replace, so a crash mid-write
            // cannot leave a truncated/corrupt save behind.
            bool ok = false;
            using (var f = Godot.FileAccess.Open(ActiveSaveTmpPath, Godot.FileAccess.ModeFlags.Write))
            {
                if (f != null)
                {
                    f.StoreString(json);
                    ok = true;
                }
            }
            if (ok)
            {
                var dir = DirAccess.Open("user://");
                string tmpName = ActiveSaveTmpPath.Substring("user://".Length);
                string finalName = ActiveSavePath.Substring("user://".Length);
                if (dir != null && dir.Rename(tmpName, finalName) == Error.Ok) return;
            }
            // fallback: direct write
            using var f2 = Godot.FileAccess.Open(ActiveSavePath, Godot.FileAccess.ModeFlags.Write);
            if (f2 != null) f2.StoreString(json);
        }
        catch (Exception e)
        {
            GD.PrintErr("Save failed: " + e.Message);
        }
    }

    public const int SaveVersion = 8;

    public SaveData Load() => LoadSlot(ActiveSlot);

    public SaveData LoadSlot(int slot)
    {
        string json = Godot.FileAccess.GetFileAsString(SlotSavePath(slot));
        if (string.IsNullOrEmpty(json)) throw new Exception("empty save");
        var d = JsonSerializer.Deserialize<SaveData>(json, SaveOpts);
        if (d == null) throw new Exception("bad save");
        Migrate(d);
        Sanitize(d);
        return d;
    }

    /// <summary>Upgrades older save versions in place (missing fields get safe defaults).</summary>
    private static void Migrate(SaveData d)
    {
        if (d.Version < 2)
        {
            // v1 saves predate persisted vitals, embers and D2 stat semantics.
            // Hp/Mp <= 0 means "unspecified" -> spawn at full health; embers start at 0.
            if (d.Hp <= 0f) { d.Hp = -1f; d.Mp = -1f; }
            if (d.Embers < 0) d.Embers = 0;
            d.Version = 2;
        }
        if (d.Version < 3)
        {
            // v2 -> v3: class & skill-tree system.
            // Existing characters become warriors; old generic skills are refunded into
            // skill points (never lost), while mapped warrior skills keep their ranks.
            var cls = DataRegistry.ClassFor("warrior");
            string oldClass = string.IsNullOrEmpty(d.ClassId) || !DataRegistry.ClassMap.ContainsKey(d.ClassId)
                ? "warrior" : d.ClassId;
            d.ClassId = oldClass;
            cls = DataRegistry.ClassFor(d.ClassId);
            // v2 attributes started from a flat base of 10; preserve allocated points on top of class base
            d.Strength = cls.BaseStr + Math.Max(0, d.Strength - 10);
            d.Dexterity = cls.BaseDex + Math.Max(0, d.Dexterity - 10);
            d.Vitality = cls.BaseVit + Math.Max(0, d.Vitality - 10);
            d.Energy = cls.BaseEnergy + Math.Max(0, d.Energy - 10);

            var oldSkills = new Dictionary<string, int>(d.Skills ?? new Dictionary<string, int>());
            d.Skills = new Dictionary<string, int>();
            int refund = 0;
            foreach (var kv in oldSkills)
            {
                if (kv.Value <= 0) continue;
                // legacy skill id remap (v2 whirlwind -> warrior w_whirlwind)
                string mappedId = kv.Key == "whirlwind" ? "w_whirlwind" : kv.Key;
                if (DataRegistry.SkillMap.TryGetValue(mappedId, out var def) && def.ClassId == d.ClassId)
                    d.Skills[def.Id] = Math.Clamp(kv.Value, 1, def.MaxRank > 0 ? def.MaxRank : 20);
                else
                    refund += kv.Value; // legacy / other-class skill: refund invested points
            }
            d.SkillPoints += refund;
            if (!string.IsNullOrEmpty(cls.StarterSkill) && d.SkillLevel(cls.StarterSkill) <= 0)
                d.Skills[cls.StarterSkill] = 1;
            d.Version = 3;
        }
        if (d.Version < 4)
        {
            // v3 -> v4: sockets, gems/runes, set/unique specials (additive only; no points touched)
            d.Gems ??= new Dictionary<string, int>();
            d.Version = 4;
        }
        if (d.Version < 5)
        {
            // v4 -> v5: story system (additive; all v4 fields & points preserved)
            d.StoryFlags ??= new List<string>();
            d.Quests ??= new Dictionary<string, QuestState>();
            d.NpcTalks ??= new Dictionary<string, int>();
            d.Chapter = Math.Clamp(d.Chapter <= 0 ? 1 : d.Chapter, 1, 6);
            // derive chapter from progress for older saves
            if (d.Depth >= 15) d.Chapter = Math.Max(d.Chapter, 5);
            else if (d.Depth >= 10) d.Chapter = Math.Max(d.Chapter, 4);
            else if (d.Depth >= 7) d.Chapter = Math.Max(d.Chapter, 3);
            else if (d.Depth >= 4) d.Chapter = Math.Max(d.Chapter, 2);
            if (d.DefeatedWarden)
            {
                d.Chapter = Math.Max(d.Chapter, 2);
                d.Quests["mq0"] = new QuestState { State = "done" };
                d.Quests["mq1"] = new QuestState { State = "done" };
                if (!d.StoryFlags.Contains("warden_defeated_once")) d.StoryFlags.Add("warden_defeated_once");
            }
            // fill completed mainline quests implied by the chapter (avoid soft-locks on old saves)
            string[] mains = { "mq0", "mq1", "mq2", "mq3", "mq4" };
            for (int mi = 0; mi < mains.Length; mi++)
            {
                if (d.Chapter >= mi + 2 && !d.Quests.ContainsKey(mains[mi]))
                    d.Quests[mains[mi]] = new QuestState { State = "done" };
            }
            d.Version = 5;
        }
        if (d.Version < 6)
        {
            // v5 -> v6: difficulty, achievements, codex and drop statistics (additive; all v5 fields preserved)
            d.Difficulty = string.IsNullOrEmpty(d.Difficulty) || !DataRegistry.DifficultyMap.ContainsKey(d.Difficulty)
                ? "normal" : d.Difficulty;
            d.UnlockedDifficulties ??= new List<string>();
            if (!d.UnlockedDifficulties.Contains("normal")) d.UnlockedDifficulties.Insert(0, "normal");
            // legacy saves that already completed the ending / final boss are treated as having cleared normal
            bool cleared = d.EndingSeen || d.UnlockedEndless || (d.Quests != null && d.Quests.ContainsKey("mq5") && d.Quests["mq5"] != null && d.Quests["mq5"].State == "done");
            if (cleared && !d.UnlockedDifficulties.Contains("nightmare")) d.UnlockedDifficulties.Add("nightmare");
            d.Achievements ??= new List<string>();
            d.AchievementProgress ??= new Dictionary<string, int>();
            d.SeenMonsters ??= new List<string>();
            d.SeenBases ??= new List<string>();
            d.SeenUniques ??= new List<string>();
            d.SeenSkills ??= new List<string>();
            d.SeenGems ??= new List<string>();
            d.DropCounts ??= new Dictionary<string, int>();
            d.DropFirstDepth ??= new Dictionary<string, int>();
            d.RarityCounts ??= new Dictionary<string, int>();
            d.Version = 6;
        }
        if (d.Version < 7)
        {
            // v6 -> v7: record granted endless milestones (additive; no existing field touched)
            d.EndlessMilestones ??= new List<int>();
            d.Version = 7;
        }
        if (d.Version < 8)
        {
            // v7 -> v8: open world (former per-floor geometry becomes one persistent world).
            // Old saves have no world coordinates; Level places the hero at Depth's region entrance.
            d.WorldX = 0f;
            d.WorldY = 0f;
            d.RegionStates ??= new Dictionary<int, WorldRegionSave>();
            // Old saves progressed floor by floor, so every boss region strictly behind the current
            // Depth must have been cleared; keeping its gate sealed would wall off the road behind
            // the hero in the continuous world, and its boss would respawn as a dead-end.
            int legacyDepth = Mathf.Clamp(d.Depth, 1, WorldMap.Cols * WorldMap.Rows);
            for (int bd = 3; bd < legacyDepth; bd += 3)
            {
                if (!d.RegionStates.TryGetValue(bd, out var st) || st == null)
                {
                    st = new WorldRegionSave();
                    d.RegionStates[bd] = st;
                }
                st.BossDefeated = true;
            }
            d.Version = 8;
        }
        if (d.Version > SaveVersion) d.Version = SaveVersion;
        d.Version = SaveVersion;
    }

    /// <summary>Repairs saves that reference removed/renamed data or contain out-of-range values.</summary>
    private static void Sanitize(SaveData d)
    {
        d.Inventory ??= new List<ItemInstance>();
        d.Equipment ??= new Dictionary<string, ItemInstance>();
        d.Skills ??= new Dictionary<string, int>();
        d.Gems ??= new Dictionary<string, int>();
        var badGems = new List<string>();
        foreach (var kv in d.Gems)
        {
            if (!DataRegistry.GemMap.ContainsKey(kv.Key) || kv.Value <= 0) { badGems.Add(kv.Key); continue; }
            d.Gems[kv.Key] = Math.Min(kv.Value, 999);
        }
        foreach (var k in badGems) d.Gems.Remove(k);

        d.Inventory.RemoveAll(it => !ValidItem(it));
        if (d.Inventory.Count > SaveData.InventorySize)
            d.Inventory.RemoveRange(SaveData.InventorySize, d.Inventory.Count - SaveData.InventorySize);

        var validSlots = new HashSet<string>(SaveData.EquipSlots);
        var badSlots = new List<string>();
        var rescued = new List<ItemInstance>();
        foreach (var kv in d.Equipment)
        {
            if (!validSlots.Contains(kv.Key) || !ValidItem(kv.Value)) { badSlots.Add(kv.Key); continue; }
            if (!SlotAccepts(kv.Key, kv.Value)) { badSlots.Add(kv.Key); continue; }
            // class-restricted gear equipped on the wrong class: move back to inventory if possible
            if (!string.IsNullOrEmpty(kv.Value.ClassReq) && kv.Value.ClassReq != d.ClassId)
            {
                badSlots.Add(kv.Key);
                rescued.Add(kv.Value);
            }
        }
        foreach (var k in badSlots) d.Equipment.Remove(k);
        foreach (var it in rescued)
            if (d.Inventory.Count < SaveData.InventorySize) d.Inventory.Add(it);

        // validate class & skills: unknown ids are dropped; other-class skills are refunded;
        // ranks are clamped to the skill's maxRank (20).
        if (string.IsNullOrEmpty(d.ClassId) || !DataRegistry.ClassMap.ContainsKey(d.ClassId))
            d.ClassId = DataRegistry.Classes.Count > 0 ? DataRegistry.Classes[0].Id : "warrior";
        var badSkills = new List<string>();
        foreach (var kv in d.Skills)
        {
            if (!DataRegistry.SkillMap.TryGetValue(kv.Key, out var def)) { badSkills.Add(kv.Key); continue; }
            if (!string.IsNullOrEmpty(def.ClassId) && def.ClassId != d.ClassId)
            {
                d.SkillPoints += Math.Max(0, kv.Value);
                badSkills.Add(kv.Key);
                continue;
            }
            if (kv.Value <= 0) { badSkills.Add(kv.Key); continue; }
            int maxRank = def.MaxRank > 0 ? def.MaxRank : 20;
            d.Skills[kv.Key] = Math.Min(kv.Value, maxRank);
        }
        foreach (var k in badSkills) d.Skills.Remove(k);

        var maxRegion = WorldMap.Cols * WorldMap.Rows;
        d.Level = Math.Max(1, d.Level);
        d.Depth = Math.Clamp(d.Depth, 1, maxRegion);
        d.MaxDepth = Math.Clamp(Math.Max(d.Depth, d.MaxDepth), d.Depth, maxRegion);
        d.Relics ??= new List<string>();
        d.SeenRelics ??= new List<string>();
        var validRelics = new List<string>();
        foreach (var rid in d.Relics)
            if (!string.IsNullOrEmpty(rid) && DataRegistry.RelicMap.ContainsKey(rid) && !validRelics.Contains(rid)) validRelics.Add(rid);
        if (validRelics.Count > 6) validRelics.RemoveRange(6, validRelics.Count - 6);
        d.Relics = validRelics;
        var seenRelics = new List<string>();
        foreach (var rid in d.SeenRelics)
            if (!string.IsNullOrEmpty(rid) && DataRegistry.RelicMap.ContainsKey(rid) && !seenRelics.Contains(rid)) seenRelics.Add(rid);
        d.SeenRelics = seenRelics;
        d.UnlockedAppearances ??= new List<string>();
        var validApp = new List<string>();
        foreach (var aid in d.UnlockedAppearances)
            if (!string.IsNullOrEmpty(aid) && System.Array.Exists(HeroSprite.Appearances, a => a.id == aid) && !validApp.Contains(aid)) validApp.Add(aid);
        d.UnlockedAppearances = validApp;
        if (!string.IsNullOrEmpty(d.Appearance) && !System.Array.Exists(HeroSprite.Appearances, a => a.id == d.Appearance)) d.Appearance = "";
        if (!string.IsNullOrEmpty(d.Appearance) && !d.UnlockedAppearances.Contains(d.Appearance)) d.Appearance = "";
        d.Prestige = Math.Clamp(d.Prestige, 0, 99);
        d.ParagonPoints = Math.Clamp(d.ParagonPoints, 0, 999);
        d.LifetimeMaxDepth = Math.Clamp(Math.Max(d.LifetimeMaxDepth, d.MaxDepth), d.MaxDepth, maxRegion);
        d.RushBestWave = Math.Clamp(d.RushBestWave, 0, 999);
        if (float.IsNaN(d.RushBestTime) || float.IsInfinity(d.RushBestTime) || d.RushBestTime < 0f) d.RushBestTime = 0f;
        d.Xp = Math.Max(0, d.Xp);
        d.Gold = Math.Max(0, d.Gold);
        d.Embers = Math.Max(0, d.Embers);
        d.Potions = Math.Clamp(d.Potions, 0, SaveData.MaxPotions);
        d.StatPoints = Math.Max(0, d.StatPoints);
        d.SkillPoints = Math.Max(0, d.SkillPoints);
        d.Strength = Math.Max(1, d.Strength);
        d.Dexterity = Math.Max(1, d.Dexterity);
        d.Vitality = Math.Max(1, d.Vitality);
        d.Energy = Math.Max(1, d.Energy);
        d.PlayTime = Math.Max(0f, d.PlayTime);
        if (float.IsNaN(d.Hp) || float.IsInfinity(d.Hp)) d.Hp = -1f;
        if (float.IsNaN(d.Mp) || float.IsInfinity(d.Mp)) d.Mp = -1f;
        // ---- v5 story state sanitize ----
        d.Chapter = Math.Clamp(d.Chapter, 1, 6);
        d.StoryFlags ??= new List<string>();
        var cleanFlags = new List<string>();
        foreach (var f in d.StoryFlags)
        {
            if (string.IsNullOrEmpty(f) || cleanFlags.Contains(f)) continue;
            cleanFlags.Add(f);
            if (cleanFlags.Count >= 256) break;
        }
        d.StoryFlags = cleanFlags;
        d.NpcTalks ??= new Dictionary<string, int>();
        var badNpc = new List<string>();
        foreach (var kv in d.NpcTalks)
        {
            if (string.IsNullOrEmpty(kv.Key) || !DataRegistry.NpcMap.ContainsKey(kv.Key)) { badNpc.Add(kv.Key); continue; }
            d.NpcTalks[kv.Key] = Math.Clamp(kv.Value, 0, 999);
        }
        foreach (var k in badNpc) d.NpcTalks.Remove(k);
        d.Quests ??= new Dictionary<string, QuestState>();
        var badQuests = new List<string>();
        foreach (var kv in d.Quests)
        {
            if (string.IsNullOrEmpty(kv.Key) || !DataRegistry.QuestMap.TryGetValue(kv.Key, out var qdef) || kv.Value == null)
            {
                badQuests.Add(kv.Key);
                continue;
            }
            if (kv.Value.State != "active" && kv.Value.State != "done") kv.Value.State = "active";
            kv.Value.Progress ??= new Dictionary<string, int>();
            int objCount = qdef.Objectives != null ? qdef.Objectives.Count : 0;
            var cleanProg = new Dictionary<string, int>();
            foreach (var pk in kv.Value.Progress)
            {
                if (!int.TryParse(pk.Key, out int oi) || oi < 0 || oi >= objCount) continue;
                var od = qdef.Objectives[oi];
                int need = Math.Max(1, od.Count);
                int val = Math.Clamp(pk.Value, 0, od.Type == "equip" || od.Type == "skill" || od.Type == "level" ? 0 : need);
                if (val > 0) cleanProg[pk.Key] = val;
            }
            kv.Value.Progress = cleanProg;
        }
        foreach (var k in badQuests) d.Quests.Remove(k);

        // ---- v6 difficulty / achievements / codex / drop stats sanitize ----
        if (string.IsNullOrEmpty(d.Difficulty) || !DataRegistry.DifficultyMap.ContainsKey(d.Difficulty))
            d.Difficulty = "normal";
        d.UnlockedDifficulties ??= new List<string>();
        var cleanDiffs = new List<string>();
        foreach (var id in d.UnlockedDifficulties)
        {
            if (string.IsNullOrEmpty(id) || !DataRegistry.DifficultyMap.ContainsKey(id) || cleanDiffs.Contains(id)) continue;
            cleanDiffs.Add(id);
        }
        if (!cleanDiffs.Contains("normal")) cleanDiffs.Insert(0, "normal");
        // if the saved difficulty is not unlocked, fall back to the highest unlocked difficulty
        if (!cleanDiffs.Contains(d.Difficulty))
        {
            string best = "normal";
            foreach (var id in cleanDiffs)
                if (DataRegistry.DifficultyFor(id).Order >= DataRegistry.DifficultyFor(best).Order) best = id;
            d.Difficulty = best;
        }
        d.UnlockedDifficulties = cleanDiffs;

        d.Achievements ??= new List<string>();
        var cleanAch = new List<string>();
        foreach (var id in d.Achievements)
        {
            if (string.IsNullOrEmpty(id) || !DataRegistry.AchievementMap.ContainsKey(id) || cleanAch.Contains(id)) continue;
            cleanAch.Add(id);
        }
        d.Achievements = cleanAch;
        d.AchievementProgress ??= new Dictionary<string, int>();
        var badAchProg = new List<string>();
        foreach (var kv in d.AchievementProgress)
        {
            if (string.IsNullOrEmpty(kv.Key) || !DataRegistry.AchievementMap.TryGetValue(kv.Key, out var ad)) { badAchProg.Add(kv.Key); continue; }
            d.AchievementProgress[kv.Key] = Math.Clamp(kv.Value, 0, Math.Max(1, ad.Target));
        }
        foreach (var k in badAchProg) d.AchievementProgress.Remove(k);

        d.SeenMonsters = CleanIdList(d.SeenMonsters, id => DataRegistry.Monsters.ContainsKey(id));
        d.SeenBases = CleanIdList(d.SeenBases, id => DataRegistry.Bases.ContainsKey(id));
        d.SeenUniques = CleanIdList(d.SeenUniques, id => DataRegistry.UniqueMap.ContainsKey(id));
        d.SeenSkills = CleanIdList(d.SeenSkills, id => DataRegistry.SkillMap.ContainsKey(id));
        d.SeenGems = CleanIdList(d.SeenGems, id => DataRegistry.GemMap.ContainsKey(id));
        d.SeenRunewords = CleanIdList(d.SeenRunewords, id => DataRegistry.RunewordMap.ContainsKey(id));

        d.DropCounts ??= new Dictionary<string, int>();
        d.DropFirstDepth ??= new Dictionary<string, int>();
        d.RarityCounts ??= new Dictionary<string, int>();
        var badDropKeys = new List<string>();
        foreach (var kv in d.DropCounts)
        {
            if (string.IsNullOrEmpty(kv.Key) || kv.Value <= 0) { badDropKeys.Add(kv.Key); continue; }
            d.DropCounts[kv.Key] = Math.Min(kv.Value, 999999);
        }
        foreach (var k in badDropKeys) d.DropCounts.Remove(k);
        foreach (var k in new List<string>(d.DropFirstDepth.Keys))
        {
            if (string.IsNullOrEmpty(k) || d.DropFirstDepth[k] <= 0) d.DropFirstDepth.Remove(k);
            else d.DropFirstDepth[k] = Math.Min(d.DropFirstDepth[k], 9999);
        }
        foreach (var k in new List<string>(d.RarityCounts.Keys))
        {
            if (string.IsNullOrEmpty(k) || d.RarityCounts[k] <= 0) d.RarityCounts.Remove(k);
            else d.RarityCounts[k] = Math.Min(d.RarityCounts[k], 999999);
        }
        // endless milestones: valid tiers only, deduped, sorted
        d.EndlessMilestones ??= new List<int>();
        var validTiers = new List<int>();
        foreach (int t in d.EndlessMilestones)
            if (t >= 1 && t <= 9999 && !validTiers.Contains(t)) validTiers.Add(t);
        validTiers.Sort();
        d.EndlessMilestones = validTiers;
        // open world region states: valid depths 1..48, bounded spawn indices, deduped
        d.RegionStates ??= new Dictionary<int, WorldRegionSave>();
        foreach (var k in new List<int>(d.RegionStates.Keys))
        {
            var s = d.RegionStates[k];
            if (k < 1 || k > WorldMap.Cols * WorldMap.Rows || s == null) { d.RegionStates.Remove(k); continue; }
            s.DeadSpawns ??= new List<int>();
            var clean = new List<int>();
            foreach (int idx in s.DeadSpawns)
                if (idx >= 0 && idx <= 256 && !clean.Contains(idx)) clean.Add(idx);
            s.DeadSpawns = clean;
            s.ShrineTrialDead ??= new List<int>();
            var cleanTrial = new List<int>();
            foreach (int idx in s.ShrineTrialDead)
                if (idx >= 0 && idx <= 4 && !cleanTrial.Contains(idx)) cleanTrial.Add(idx);
            s.ShrineTrialDead = cleanTrial;
            if (!s.ShrineTrialActive || !s.ShrineUsed)
            {
                s.ShrineTrialActive = false;
                s.ShrineTrialDead.Clear();
            }
            s.SteleDead ??= new List<int>();
            var cleanStele = new List<int>();
            foreach (int idx in s.SteleDead)
                if (idx >= 0 && idx <= 4 && !cleanStele.Contains(idx)) cleanStele.Add(idx);
            s.SteleDead = cleanStele;
            if (!s.SteleActive || !s.SteleUsed)
            {
                s.SteleActive = false;
                s.SteleDead.Clear();
            }
            s.GatheredNodes ??= new List<int>();
            var cleanGather = new List<int>();
            foreach (int idx in s.GatheredNodes)
                if (idx >= 0 && idx <= 7 && !cleanGather.Contains(idx)) cleanGather.Add(idx);
            cleanGather.Sort();
            s.GatheredNodes = cleanGather;
            // a sealed vault can only have been opened after its region's bounty champion fell
            if (!s.ChampionDefeated) s.VaultOpened = false;
            s.Pickups ??= new List<WorldPickupSave>();
            var cleanPickups = new List<WorldPickupSave>();
            float maxX = WorldMap.Cols * WorldMap.RegionSize * Level.Tile - 1f;
            float maxY = WorldMap.Rows * WorldMap.RegionSize * Level.Tile - 1f;
            foreach (var pk in s.Pickups)
            {
                if (pk == null || pk.Kind < 0 || pk.Kind > 2) continue;
                if (!float.IsFinite(pk.X)) pk.X = 0f;
                if (!float.IsFinite(pk.Y)) pk.Y = 0f;
                pk.X = Mathf.Clamp(pk.X, 0f, maxX);
                pk.Y = Mathf.Clamp(pk.Y, 0f, maxY);
                if (pk.Kind == 0)
                {
                    if (!ValidItem(pk.Item)) continue;
                    pk.Gold = 0;
                }
                else
                {
                    pk.Item = null;
                    pk.Gold = pk.Kind == 1 ? Math.Clamp(pk.Gold, 0, 99999999) : 0;
                    if (pk.Kind == 1 && pk.Gold <= 0) continue;
                }
                cleanPickups.Add(pk);
                if (cleanPickups.Count >= 96) break;
            }
            s.Pickups = cleanPickups;
        }
        if (!float.IsFinite(d.WorldX)) d.WorldX = 0f;
        if (!float.IsFinite(d.WorldY)) d.WorldY = 0f;
        d.WorldX = Mathf.Clamp(d.WorldX, 0f, WorldMap.Cols * WorldMap.RegionSize * Level.Tile - 1f);
        d.WorldY = Mathf.Clamp(d.WorldY, 0f, WorldMap.Rows * WorldMap.RegionSize * Level.Tile - 1f);
        d.Version = SaveVersion;
    }

    /// <summary>Validates and normalises an item instance (equipment, inventory or ground pickup).</summary>
    private static bool ValidItem(ItemInstance it)
    {
        if (it == null || string.IsNullOrEmpty(it.BaseId) || !DataRegistry.Bases.ContainsKey(it.BaseId)) return false;
        it.Mods ??= new Dictionary<string, float>();
        it.Affixes ??= new List<AffixRoll>();
        it.Socketed ??= new List<string>();
        it.Ilvl = Math.Max(1, it.Ilvl);
        it.ReqLevel = Math.Max(1, it.ReqLevel);
        it.Upgrade = Math.Clamp(it.Upgrade, 0, ItemInstance.MaxUpgrade);
        if (string.IsNullOrEmpty(it.Name)) it.Name = DataRegistry.Bases[it.BaseId].Name;
        // normalise rarity; unknown values fall back to normal
        string rarity = (it.Rarity ?? "normal").ToLowerInvariant();
        if (rarity != "magic" && rarity != "rare" && rarity != "unique") rarity = "normal";
        it.Rarity = rarity;
        // sockets: clamp count to the rarity cap, drop unknown gem ids / overflow
        int maxSockets = Crafting.SocketMaxFor(it.RarityEnum);
        it.SocketCount = Math.Clamp(it.SocketCount, 0, maxSockets);
        it.Socketed.RemoveAll(g => string.IsNullOrEmpty(g) || !DataRegistry.GemMap.ContainsKey(g));
        if (it.Socketed.Count > it.SocketCount)
            it.Socketed.RemoveRange(it.SocketCount, it.Socketed.Count - it.SocketCount);
        var rw = DataRegistry.MatchRuneword(it);
        it.RunewordId = rw != null ? rw.Id : null;
        // drop affix rolls referencing removed/unknown affixes
        it.Affixes.RemoveAll(a => a == null || string.IsNullOrEmpty(a.Id) || !DataRegistry.Affixes.ContainsKey(a.Id));
        // drop removed/unknown stat keys and non-finite values
        var cleanMods = new Dictionary<string, float>();
        foreach (var kv in it.Mods)
        {
            if (string.IsNullOrEmpty(kv.Key) || !ItemGenerator.StatNames.ContainsKey(kv.Key)) continue;
            if (float.IsNaN(kv.Value) || float.IsInfinity(kv.Value)) continue;
            cleanMods[kv.Key] = kv.Value;
        }
        it.Mods = cleanMods;
        return true;
    }

    private static List<string> CleanIdList(List<string> src, System.Func<string, bool> valid)
    {
        var outList = new List<string>();
        if (src == null) return outList;
        foreach (var id in src)
        {
            if (string.IsNullOrEmpty(id) || !valid(id) || outList.Contains(id)) continue;
            outList.Add(id);
        }
        return outList;
    }

    private static bool SlotAccepts(string slot, ItemInstance it)
    {
        string itemSlot = it.Slot;
        if (itemSlot == "ring") return slot == "ring1" || slot == "ring2";
        return slot == itemSlot;
    }

    public void Notify(string msg, Color? color = null)
    {
        Ui?.Hud?.AddMessage(msg, color ?? new Color("#d8d4c8"));
    }
}
