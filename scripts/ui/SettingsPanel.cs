using Godot;

namespace AshenDepths;

/// <summary>Settings window: music/sfx volume sliders and fullscreen toggle (auto-saved).</summary>
public partial class SettingsPanel : Control
{
    private readonly Rect2 _win = new(184, 66, 272, 250);
    private Rect2 _musicRect, _sfxRect, _fullRect, _autoRect, _keysRect;
    private int _drag = -1; // 0 = music, 1 = sfx

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        _musicRect = new Rect2(288, 134, 110, 8);
        _sfxRect = new Rect2(288, 168, 110, 8);
        _fullRect = new Rect2(288, 198, 64, 20);
        _autoRect = new Rect2(288, 228, 64, 20);
        _keysRect = new Rect2(288, 258, 64, 20);
    }

    public void Open()
    {
        Visible = true;
        _drag = -1;
        QueueRedraw();
    }

    public void Close()
    {
        Visible = false;
        _drag = -1;
        GameSettings.Save();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.55f));
        PanelKit.DrawWindow(this, _win, "设置");

        DrawSlider("音乐音量", _musicRect, GameSettings.MusicVolume, _drag == 0);
        DrawSlider("音效音量", _sfxRect, GameSettings.SfxVolume, _drag == 1);

        bool fs = GameSettings.Fullscreen;
        UiKit.DrawText(this, "全屏显示", 200, 201, UiKit.TextCol, 12);
        DrawRect(_fullRect, fs ? new Color(0.18f, 0.3f, 0.2f, 0.95f) : new Color(0.1f, 0.09f, 0.16f, 0.95f));
        DrawRect(new Rect2(_fullRect.Position.X, _fullRect.Position.Y, _fullRect.Size.X, 1), new Color(0.4f, 0.36f, 0.52f, 0.9f));
        DrawRect(new Rect2(_fullRect.Position.X, _fullRect.Position.Y + _fullRect.Size.Y - 1, _fullRect.Size.X, 1), new Color(0.08f, 0.07f, 0.12f, 0.9f));
        UiKit.DrawText(this, fs ? "开启" : "关闭", _fullRect.Position.X + _fullRect.Size.X / 2f, _fullRect.Position.Y + 4, fs ? UiKit.Gold : UiKit.Muted, 12, false, 1);

        bool auto = GameSettings.AutoPotion;
        UiKit.DrawText(this, "自动饮药", 200, 231, UiKit.TextCol, 12);
        UiKit.DrawText(this, "生命≤30%时", 360, 233, UiKit.Muted, 10);
        DrawRect(_autoRect, auto ? new Color(0.18f, 0.3f, 0.2f, 0.95f) : new Color(0.1f, 0.09f, 0.16f, 0.95f));
        DrawRect(new Rect2(_autoRect.Position.X, _autoRect.Position.Y, _autoRect.Size.X, 1), new Color(0.4f, 0.36f, 0.52f, 0.9f));
        DrawRect(new Rect2(_autoRect.Position.X, _autoRect.Position.Y + _autoRect.Size.Y - 1, _autoRect.Size.X, 1), new Color(0.08f, 0.07f, 0.12f, 0.9f));
        UiKit.DrawText(this, auto ? "开启" : "关闭", _autoRect.Position.X + _autoRect.Size.X / 2f, _autoRect.Position.Y + 4, auto ? UiKit.Gold : UiKit.Muted, 12, false, 1);

        UiKit.DrawText(this, "技能快捷键", 200, 261, UiKit.TextCol, 12);
        UiKit.DrawText(this, "1-0 / F1-F8", 360, 263, UiKit.Muted, 10);
        DrawRect(_keysRect, new Color(0.12f, 0.1f, 0.2f, 0.95f));
        DrawRect(new Rect2(_keysRect.Position.X, _keysRect.Position.Y, _keysRect.Size.X, 1), new Color(0.4f, 0.36f, 0.52f, 0.9f));
        DrawRect(new Rect2(_keysRect.Position.X, _keysRect.Position.Y + _keysRect.Size.Y - 1, _keysRect.Size.X, 1), new Color(0.08f, 0.07f, 0.12f, 0.9f));
        UiKit.DrawText(this, "设置", _keysRect.Position.X + _keysRect.Size.X / 2f, _keysRect.Position.Y + 4, UiKit.Gold, 12, false, 1);

        UiKit.DrawText(this, "点击 X 或按 Esc 关闭，设置自动保存", 320, 296, UiKit.Muted, 12, false, 1);
    }

    private void DrawSlider(string label, Rect2 r, float value, bool active)
    {
        UiKit.DrawText(this, label, 200, r.Position.Y - 8, UiKit.TextCol, 12);
        DrawRect(new Rect2(r.Position.X - 1, r.Position.Y - 1, r.Size.X + 2, r.Size.Y + 2), new Color("#0a0810"));
        DrawRect(r, new Color("#1c1830"));
        float frac = Mathf.Clamp(value, 0f, 1f);
        DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X * frac, r.Size.Y), active ? new Color("#b0a0ff") : new Color("#7c6ad8"));
        float kx = r.Position.X + r.Size.X * frac;
        DrawRect(new Rect2(kx - 3, r.Position.Y - 3, 6, r.Size.Y + 6), new Color("#f2d16b"));
        UiKit.DrawText(this, $"{Mathf.RoundToInt(frac * 100f)}%", 444, r.Position.Y - 8, UiKit.Gold, 12, false, 2);
    }

    private void SetFromMouse(int which, float x)
    {
        var r = which == 0 ? _musicRect : _sfxRect;
        float v = Mathf.Clamp((x - r.Position.X) / r.Size.X, 0f, 1f);
        if (which == 0) GameSettings.MusicVolume = v;
        else GameSettings.SfxVolume = v;
        GameSettings.ApplyAudio();
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                if (PanelKit.CloseRect(_win).HasPoint(mb.Position))
                {
                    Close();
                    AcceptEvent();
                    return;
                }
                if (_musicRect.Grow(5).HasPoint(mb.Position))
                {
                    _drag = 0;
                    SetFromMouse(0, mb.Position.X);
                    AcceptEvent();
                    return;
                }
                if (_sfxRect.Grow(5).HasPoint(mb.Position))
                {
                    _drag = 1;
                    SetFromMouse(1, mb.Position.X);
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                    AcceptEvent();
                    return;
                }
                if (_fullRect.HasPoint(mb.Position))
                {
                    GameSettings.Fullscreen = !GameSettings.Fullscreen;
                    GameSettings.ApplyWindow();
                    GameSettings.Save();
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
                if (_autoRect.HasPoint(mb.Position))
                {
                    GameSettings.AutoPotion = !GameSettings.AutoPotion;
                    GameSettings.Save();
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
                if (_keysRect.HasPoint(mb.Position))
                {
                    Close();
                    Game.I.Ui.OpenHotkeys();
                    AcceptEvent();
                    return;
                }
            }
            else if (_drag >= 0)
            {
                _drag = -1;
                GameSettings.Save();
                AudioManager.I?.PlaySfx("ui_click", -8f);
                QueueRedraw();
            }
            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion mm && _drag >= 0)
        {
            SetFromMouse(_drag, mm.Position.X);
            AcceptEvent();
        }
    }
}
