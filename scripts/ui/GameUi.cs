using Godot;

namespace AshenDepths;

/// <summary>Owns all UI layers (HUD, panels, menus) and routes hotkeys.</summary>
public partial class GameUi : CanvasLayer
{
    public Hud Hud;
    public InventoryPanel Inventory;
    public CharacterPanel Character;
    public SkillPanel Skills;
    public MainMenu Menu;
    public DeathScreen Death;
    public PauseMenu Pause;
    public AltarPanel Altar;
    public CraftPanel Craft;
    public GemPanel Gem;
    public DialoguePanel Dialogue;
    public QuestLogPanel QuestLog;
    public NpcShopPanel Shop;
    public EndingScreen Ending;
    public DifficultyPanel DiffPanel;
    public AchievementPanel Achievement;
    public CodexPanel Codex;
    public VictoryScreen Victory;
    public SettingsPanel Settings;
    public HotkeyPanel Hotkeys;
    public RelicChoicePanel RelicChoice;
    public WorldMapPanel WorldMap;

    public bool MenuVisible => Menu != null && Menu.Visible;

    public bool IsModalOpen =>
        (Inventory != null && Inventory.Visible) ||
        (Character != null && Character.Visible) ||
        (Skills != null && Skills.Visible) ||
        (Pause != null && Pause.Visible) ||
        (Death != null && Death.Visible) ||
        (Altar != null && Altar.Visible) ||
        (Craft != null && Craft.Visible) ||
        (Gem != null && Gem.Visible) ||
        (Dialogue != null && Dialogue.Visible) ||
        (QuestLog != null && QuestLog.Visible) ||
        (Shop != null && Shop.Visible) ||
        (Ending != null && Ending.Visible) ||
        (DiffPanel != null && DiffPanel.Visible) ||
        (Achievement != null && Achievement.Visible) ||
        (Codex != null && Codex.Visible) ||
        (Victory != null && Victory.Visible) ||
        (Settings != null && Settings.Visible) ||
        (Hotkeys != null && Hotkeys.Visible) ||
        (RelicChoice != null && RelicChoice.Visible) ||
        (WorldMap != null && WorldMap.Visible) ||
        MenuVisible;

    public void Build()
    {
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;

        Hud = new Hud { Name = "Hud", Visible = false };
        AddChild(Hud);
        Hud.Build();

        Inventory = new InventoryPanel { Name = "Inventory", Visible = false };
        AddChild(Inventory);
        Inventory.Build();

        Character = new CharacterPanel { Name = "Character", Visible = false };
        AddChild(Character);
        Character.Build();

        Skills = new SkillPanel { Name = "Skills", Visible = false };
        AddChild(Skills);
        Skills.Build();

        Death = new DeathScreen { Name = "Death", Visible = false };
        AddChild(Death);
        Death.Build();

        Pause = new PauseMenu { Name = "Pause", Visible = false };
        AddChild(Pause);
        Pause.Build();

        Altar = new AltarPanel { Name = "AltarPanel", Visible = false };
        AddChild(Altar);
        Altar.Build();

        Craft = new CraftPanel { Name = "CraftPanel", Visible = false };
        AddChild(Craft);
        Craft.Build();

        Gem = new GemPanel { Name = "GemPanel", Visible = false };
        AddChild(Gem);
        Gem.Build();

        Dialogue = new DialoguePanel { Name = "DialoguePanel", Visible = false };
        AddChild(Dialogue);
        Dialogue.Build();

        QuestLog = new QuestLogPanel { Name = "QuestLogPanel", Visible = false };
        AddChild(QuestLog);
        QuestLog.Build();

        Shop = new NpcShopPanel { Name = "NpcShopPanel", Visible = false };
        AddChild(Shop);
        Shop.Build();

        Ending = new EndingScreen { Name = "EndingScreen", Visible = false };
        AddChild(Ending);
        Ending.Build();


        Achievement = new AchievementPanel { Name = "AchievementPanel", Visible = false };
        AddChild(Achievement);
        Achievement.Build();

        Codex = new CodexPanel { Name = "CodexPanel", Visible = false };
        AddChild(Codex);
        Codex.Build();

        Victory = new VictoryScreen { Name = "Victory", Visible = false };
        AddChild(Victory);
        Victory.Build();

        Menu = new MainMenu { Name = "Menu", Visible = false };
        AddChild(Menu);
        Menu.Build();

        Settings = new SettingsPanel { Name = "Settings", Visible = false };
        AddChild(Settings);
        Settings.Build();

        Hotkeys = new HotkeyPanel { Name = "HotkeyPanel", Visible = false };
        AddChild(Hotkeys);
        Hotkeys.Build();

        // Difficulty panel is added last so it draws above the main menu when opened from there.
        DiffPanel = new DifficultyPanel { Name = "DifficultyPanel", Visible = false };
        AddChild(DiffPanel);
        DiffPanel.Build();

        RelicChoice = new RelicChoicePanel { Name = "RelicChoice", Visible = false };
        AddChild(RelicChoice);
        RelicChoice.Build();

        WorldMap = new WorldMapPanel { Name = "WorldMapPanel", Visible = false };
        AddChild(WorldMap);
    }

    public void OpenRelicChoice(System.Collections.Generic.List<string> relicIds, System.Action onDone, bool allowSkip = true)
    {
        if (RelicChoice == null) { onDone?.Invoke(); return; }
        RelicChoice.Open(relicIds, onDone, allowSkip);
    }

    public void ShowMenu(bool hasSave)
    {
        CloseAllPanels();
        GetTree().Paused = false;
        Death.Visible = false;
        Pause.Visible = false;
        if (Altar != null) Altar.Visible = false;
        if (Craft != null) Craft.Visible = false;
        if (Gem != null) Gem.Visible = false;
        if (Dialogue != null) Dialogue.Visible = false;
        if (QuestLog != null) QuestLog.Visible = false;
        if (Shop != null) Shop.Visible = false;
        if (Ending != null) Ending.Visible = false;
        if (DiffPanel != null) DiffPanel.Visible = false;
        if (Achievement != null) Achievement.Visible = false;
        if (Codex != null) Codex.Visible = false;
        if (Victory != null) Victory.Visible = false;
        if (Settings != null) Settings.Visible = false;
        if (Hotkeys != null) Hotkeys.Visible = false;
        if (WorldMap != null) WorldMap.Visible = false;
        Hud.Visible = false;
        Menu.Visible = true;
        Menu.SetHasSave(hasSave);
    }

    public void HideMenu()
    {
        Menu.Visible = false;
        Hud.Visible = true;
        Death.Visible = false;
        if (Victory != null) Victory.Visible = false;
        if (Settings != null) Settings.Visible = false;
        if (Hotkeys != null) Hotkeys.Visible = false;
    }

    public void OpenSettings()
    {
        Settings.Open();
        AudioManager.I?.PlaySfx("select", -8f, 0.03f);
    }

    public void OpenHotkeys()
    {
        if (Hotkeys == null) return;
        Hotkeys.Open();
        AudioManager.I?.PlaySfx("select", -8f, 0.03f);
    }

    public void BindLevel(Level level)
    {
        Hud?.Bind(level);
        Inventory?.Bind(level);
        Character?.Bind(level);
        Skills?.Bind(level);
        Altar?.Bind(level);
        Craft?.Bind(level);
        Gem?.Bind(level);
        Shop?.Bind(level);
    }

    public void CloseAllPanels()
    {
        if (RelicChoice != null && RelicChoice.Visible) { RelicChoice.Visible = false; GetTree().Paused = false; }
        if (Hotkeys != null) Hotkeys.Visible = false;
        if (Inventory != null) Inventory.Visible = false;
        if (Character != null) Character.Visible = false;
        if (Skills != null) Skills.Visible = false;
        if (Altar != null) Altar.Visible = false;
        if (Craft != null) Craft.Visible = false;
        if (Gem != null) Gem.Visible = false;
        if (QuestLog != null) QuestLog.Visible = false;
        if (Shop != null) Shop.Visible = false;
        if (Achievement != null) Achievement.Visible = false;
        if (Codex != null) Codex.Visible = false;
        if (WorldMap != null) WorldMap.Visible = false;
    }

    public void BeginAutoDialogue(string nodeId, string speakerNpcId, System.Action onClose, bool lockClose = false)
    {
        if (Dialogue == null) return;
        CloseAllPanels();
        Dialogue.BeginNode(nodeId, speakerNpcId, onClose, lockClose);
        if (Dialogue.Visible)
        {
            Dialogue.Visible = true;
            GetTree().Paused = true;
        }
        else onClose?.Invoke();
    }

    public void OpenDialogue(Npc npc)
    {
        if (npc == null || npc.Def == null) return;
        if (Dialogue == null) return;
        CloseAllPanels();
        Dialogue.Begin(npc);
        if (Dialogue.Visible)
        {
            Dialogue.Visible = true;
            GetTree().Paused = true;
        }
    }

    public void CloseDialogue()
    {
        if (Dialogue != null && Dialogue.Visible)
        {
            Dialogue.Close();
            GetTree().Paused = false;
        }
    }

    public void OpenShop(string npcId)
    {
        if (Shop == null) return;
        Shop.Open(npcId);
        Shop.Visible = true;
        GetTree().Paused = true;
    }

    public void CloseShop()
    {
        if (Shop != null && Shop.Visible)
        {
            Shop.Visible = false;
            GetTree().Paused = false;
        }
    }

    public void OpenCraftFromDialogue()
    {
        CloseAllPanels();
        if (Craft != null) Craft.Visible = true;
        GetTree().Paused = false;
        AudioManager.I?.PlaySfx("ui_click", -8f, 0.03f);
    }

    public void ShowEnding()
    {
        CloseAllPanels();
        GetTree().Paused = false;
        if (Ending != null)
        {
            Ending.Visible = true;
            GetTree().Paused = true;
        }
    }

    public void HideEnding()
    {
        if (Ending != null) Ending.Visible = false;
        GetTree().Paused = false;
    }

    public void OpenDifficulty(bool fromPause)
    {
        if (DiffPanel == null) return;
        if (fromPause)
        {
            if (Game.I != null && Game.I.InBossRush)
            {
                Game.I.Notify("试炼塔中无法切换难度", UiKit.Red);
                AudioManager.I?.PlaySfx("error", -8f);
                return;
            }
            string cur = Game.I?.Data?.Difficulty ?? "normal";
            DiffPanel.Open(cur, (id) =>
            {
                if (Difficulty.SwitchTo(id, rebuildFloor: true))
                {
                    // Rebuilding the floor unpauses the tree; hide the pause overlay too, otherwise
                    // a pause menu is left covering a running game (modal input block + live enemies).
                    if (Pause != null) Pause.Visible = false;
                    GetTree().Paused = false;
                }
            }, true);
            return;
        }
        // Main-menu selection applies to the next new game; unlock state comes from the active
        // slot's save file (not the in-memory Data, which may be empty or belong to another slot).
        var slotSave = Game.I != null ? Game.I.PeekSlot(Game.I.ActiveSlot) : null;
        var source = slotSave ?? new SaveData();
        string curNew = Game.I?.NewGameDifficulty ?? "normal";
        if (!Difficulty.IsUnlocked(curNew, source)) curNew = "normal";
        if (Game.I != null) Game.I.NewGameDifficulty = curNew;
        DiffPanel.Open(curNew, (id) => { Game.I.NewGameDifficulty = id; }, false, source);
    }

    public void OpenAchievement()
    {
        CloseAllPanels();
        if (Achievement != null) { Achievement.Visible = true; AudioManager.I?.PlaySfx("ui_click", -8f, 0.03f); }
    }

    public void OpenCodex(string tab = null)
    {
        CloseAllPanels();
        Codex?.Open(tab);
    }

    public void OpenAltar()
    {
        CloseAllPanels();
        Altar.Visible = true;
        AudioManager.I?.PlaySfx("select", -8f, 0.03f);
    }

    public void ShowVictory()
    {
        CloseAllPanels();
        Victory.Visible = true;
        GetTree().Paused = true;
    }

    public void HideVictory()
    {
        Victory.Visible = false;
        GetTree().Paused = false;
    }

    public void ShowDeath()
    {
        if (Dialogue != null && Dialogue.Visible) { Dialogue.Close(); GetTree().Paused = false; }
        CloseAllPanels();
        Death.Visible = true;
    }

    public void HideDeath()
    {
        Death.Visible = false;
    }

    public void OpenPause()
    {
        Pause.Visible = true;
        GetTree().Paused = true;
    }

    public void Resume()
    {
        Pause.Visible = false;
        GetTree().Paused = false;
    }

    private void Toggle(Control panel)
    {
        bool show = !panel.Visible;
        CloseAllPanels();
        panel.Visible = show;
        // MakeButton already plays ui_click for button-driven toggles; only play here
        // when opened via hotkey (no button involved).
        if (show) AudioManager.I?.PlaySfx("ui_click", -8f);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Game.I == null || Game.I.Ui != this) return;
        if (Settings != null && Settings.Visible)
        {
            if (@event is InputEventKey sk && sk.Pressed && !sk.Echo && (sk.PhysicalKeycode == Key.Escape || sk.Keycode == Key.Escape))
            {
                Settings.Close();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (Hotkeys != null && Hotkeys.Visible) return;
        if (RelicChoice != null && RelicChoice.Visible) return;
        if (!Game.I.InGame || MenuVisible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo)
        {
            Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            if (Death.Visible)
            {
                if (key == Key.Escape) Game.I.BackToMenu(true);
                return;
            }
            if (Victory.Visible)
            {
                if (key == Key.Escape) HideVictory();
                return;
            }
            if (Dialogue.Visible || Shop.Visible || Ending.Visible || DiffPanel.Visible) return;
            if (key == Key.Escape)
            {
                if (Pause.Visible)
                {
                    Resume();
                }
                else if (Inventory.Visible || Character.Visible || Skills.Visible || Altar.Visible || Craft.Visible || Gem.Visible || QuestLog.Visible || Achievement.Visible || Codex.Visible || WorldMap.Visible)
                {
                    CloseAllPanels();
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                }
                else
                {
                    OpenPause();
                }
                return;
            }
            if (Pause.Visible) return;
            if (key == Key.I || key == Key.Tab) Toggle(Inventory);
            else if (key == Key.C) Toggle(Character);
            else if (key == Key.K) Toggle(Skills);
            else if (key == Key.F) Toggle(Craft);
            else if (key == Key.G) Toggle(Gem);
            else if (key == Key.J) Toggle(QuestLog);
            else if (key == Key.U) Toggle(Achievement);
            else if (key == Key.B) Toggle(Codex);
            else if (key == Key.M)
            {
                if (WorldMap.Visible) { CloseAllPanels(); AudioManager.I?.PlaySfx("ui_click", -8f); }
                else { CloseAllPanels(); WorldMap.Open(); AudioManager.I?.PlaySfx("ui_click", -8f); }
            }
        }
    }
}
