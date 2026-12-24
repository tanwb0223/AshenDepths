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
    public VictoryScreen Victory;
    public SettingsPanel Settings;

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
        (Victory != null && Victory.Visible) ||
        (Settings != null && Settings.Visible) ||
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

        Victory = new VictoryScreen { Name = "Victory", Visible = false };
        AddChild(Victory);
        Victory.Build();

        Menu = new MainMenu { Name = "Menu", Visible = false };
        AddChild(Menu);
        Menu.Build();

        Settings = new SettingsPanel { Name = "Settings", Visible = false };
        AddChild(Settings);
        Settings.Build();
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
        if (Victory != null) Victory.Visible = false;
        if (Settings != null) Settings.Visible = false;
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
    }

    public void OpenSettings()
    {
        Settings.Open();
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
    }

    public void CloseAllPanels()
    {
        if (Inventory != null) Inventory.Visible = false;
        if (Character != null) Character.Visible = false;
        if (Skills != null) Skills.Visible = false;
        if (Altar != null) Altar.Visible = false;
        if (Craft != null) Craft.Visible = false;
        if (Gem != null) Gem.Visible = false;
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
            if (key == Key.Escape)
            {
                if (Pause.Visible)
                {
                    Resume();
                }
                else if (Inventory.Visible || Character.Visible || Skills.Visible || Altar.Visible || Craft.Visible || Gem.Visible)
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
        }
    }
}
