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
    public bool Paused;
    private float _autosaveTimer;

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
        DataRegistry.EnsureLoaded();
        UiKit.Init();
    }

    public override void _Process(double delta)
    {
        if (!InGame) return;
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
            if (InGame) Save();
            GetTree().Quit();
        }
    }

    public void Boot(Main main)
    {
        Root = main;
        Ui = new GameUi { Name = "Ui" };
        Root.AddChild(Ui);
        Ui.Build();
        ShowMenu();
    }

    public bool HasSave() => Godot.FileAccess.FileExists("user://save.json");

    public void ShowMenu()
    {
        FreeLevel();
        InGame = false;
        Ui.ShowMenu(HasSave());
        AudioManager.I?.PlayMusic("title");
    }

    public void StartNewGame()
    {
        Data = SaveData.CreateNew();
        Data.FloorSeed = new Random().Next(1, 999999);
        InGame = true;
        _autosaveTimer = 0f;
        GetTree().Paused = false;
        Ui.HideMenu();
        EnterFloor(1);
        Save();
        Ui.Hud.AddMessage("欢迎来到灰烬深渊。击败深处的守望者！", new Color("#ffd84a"));
        Ui.Hud.AddMessage("WASD 或 鼠标左键 移动 · 点击敌人攻击", new Color("#9a96ac"));
    }

    public void ContinueGame()
    {
        try
        {
            Data = Load();
        }
        catch (Exception e)
        {
            GD.PrintErr("Load failed: " + e.Message);
            Data = SaveData.CreateNew();
            Data.FloorSeed = new Random().Next(1, 999999);
        }
        InGame = true;
        _autosaveTimer = 0f;
        GetTree().Paused = false;
        Ui.HideMenu();
        EnterFloor(Data.Depth);
        Ui.Hud.AddMessage($"继续旅程 · 第 {Data.Depth} 层", new Color("#ffd84a"));
    }

    public void EnterFloor(int depth)
    {
        FreeLevel();
        if (Data.FloorSeed == 0) Data.FloorSeed = new Random().Next(1, 999999);
        Data.Depth = depth;
        _autosaveTimer = 0f;
        GetTree().Paused = false;
        var level = new Level { Depth = depth, Seed = Data.FloorSeed, Name = "Level" };
        Root.AddChild(level);
        Level = level;
        Ui.BindLevel(level);
        AudioManager.I?.PlayMusic(level.IsBossFloor ? "boss" : "dungeon");
    }

    public void Descend()
    {
        Data.Depth++;
        Data.FloorSeed = new Random().Next(1, 999999);
        Save();
        EnterFloor(Data.Depth);
        Ui.Hud.AddMessage($"你深入到了第 {Data.Depth} 层。", new Color("#ffd84a"));
        if (Data.Depth % 3 == 0)
            Ui.Hud.AddMessage("空气中弥漫着危险的气息……", new Color("#e85a4a"));
    }

    public void RetryFloor()
    {
        Ui.HideDeath();
        EnterFloor(Data.Depth);
    }

    public void FreeLevel()
    {
        if (Level != null && IsInstanceValid(Level)) Level.QueueFree();
        Level = null;
    }

    public void OnPlayerDied()
    {
        AudioManager.I?.PlaySfx("player_die");
        Ui.ShowDeath();
    }

    public void BackToMenu(bool save)
    {
        if (save && InGame) Save();
        GetTree().Paused = false;
        Paused = false;
        Ui.HideDeath();
        Ui.CloseAllPanels();
        ShowMenu();
    }

    public void Save()
    {
        if (!InGame) return;
        try
        {
            string json = JsonSerializer.Serialize(Data, SaveOpts);
            using var f = Godot.FileAccess.Open("user://save.json", Godot.FileAccess.ModeFlags.Write);
            if (f != null) f.StoreString(json);
        }
        catch (Exception e)
        {
            GD.PrintErr("Save failed: " + e.Message);
        }
    }

    public SaveData Load()
    {
        string json = Godot.FileAccess.GetFileAsString("user://save.json");
        if (string.IsNullOrEmpty(json)) throw new Exception("empty save");
        var d = JsonSerializer.Deserialize<SaveData>(json, SaveOpts);
        if (d == null) throw new Exception("bad save");
        d.Inventory ??= new List<ItemInstance>();
        d.Equipment ??= new Dictionary<string, ItemInstance>();
        d.Skills ??= new Dictionary<string, int>();
        return d;
    }

    public void Notify(string msg, Color? color = null)
    {
        Ui?.Hud?.AddMessage(msg, color ?? new Color("#d8d4c8"));
    }
}
