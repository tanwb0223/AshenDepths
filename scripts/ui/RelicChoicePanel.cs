using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Relic picker (遗物抉择): shows up to 3 relic cards and lets the player choose one
/// (or skip when allowed). Pauses the tree while open.
/// </summary>
public partial class RelicChoicePanel : Control
{
    private static readonly Rect2 Win = new(60, 60, 520, 236);
    private readonly List<string> _choices = new();
    private readonly Rect2[] _cardRects = new Rect2[3];
    private Action _onDone;
    private bool _allowSkip;
    private int _hover = -1;
    private float _t;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        for (int i = 0; i < 3; i++) _cardRects[i] = new Rect2(78 + i * 168, 108, 152, 122);
    }

    public void Open(List<string> relicIds, Action onDone, bool allowSkip = true)
    {
        _choices.Clear();
        if (relicIds != null) _choices.AddRange(relicIds);
        _onDone = onDone;
        _allowSkip = allowSkip;
        _hover = -1;
        Visible = true;
        GetTree().Paused = true;
        QueueRedraw();
    }

    /// <summary>Test/dev helper: picks the card at the given index (or skips when out of range).</summary>
    public void DebugChoose(int index)
    {
        if (!Visible) return;
        Choose(index >= 0 && index < _choices.Count ? _choices[index] : null);
    }

    public int ChoiceCount => _choices.Count;

    private void Choose(string id)
    {
        if (!string.IsNullOrEmpty(id)) Relics.Grant(Game.I.Data, id);
        Visible = false;
        GetTree().Paused = false;
        var cb = _onDone;
        _onDone = null;
        AudioManager.I?.PlaySfx("chest_open", -6f, 0.05f);
        cb?.Invoke();
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int h = -1;
        for (int i = 0; i < _choices.Count && i < 3; i++)
            if (_cardRects[i].HasPoint(m)) h = i;
        _hover = h;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.62f));
        PanelKit.DrawWindow(this, Win, "遗物抉择");
        UiKit.DrawText(this, $"选择 1 件遗物（本次冒险持有 {Relics.HeldCount(Game.I.Data)}/{Relics.MaxHeld}）", 320, 82, UiKit.Muted, 12, false, 1);
        for (int i = 0; i < _choices.Count && i < 3; i++)
        {
            var rd = DataRegistry.Relic(_choices[i]);
            if (rd == null) continue;
            var r = _cardRects[i];
            bool hov = _hover == i;
            Color accent = Color.FromHtml(string.IsNullOrEmpty(rd.Color) ? "#c8a860" : rd.Color);
            DrawRect(r, hov ? new Color(0.14f, 0.12f, 0.24f, 0.96f) : new Color(0.07f, 0.06f, 0.12f, 0.9f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 2), new Color(accent.R, accent.G, accent.B, hov ? 0.95f : 0.6f));
            DrawRect(new Rect2(r.Position.X, r.End.Y - 1, r.Size.X, 1), new Color(0.2f, 0.18f, 0.3f, 0.8f));
            float cx = r.Position.X + r.Size.X / 2f;
            // relic sigil: diamond with glow
            float pulse = 0.75f + 0.25f * Mathf.Sin(_t * 3.2f + i);
            DrawRect(new Rect2(cx - 9, r.Position.Y + 15, 18, 18), new Color(accent.R, accent.G, accent.B, 0.18f * pulse));
            DrawRect(new Rect2(cx - 6, r.Position.Y + 18, 12, 12), accent);
            DrawRect(new Rect2(cx - 3, r.Position.Y + 21, 6, 6), new Color(1f, 1f, 1f, 0.85f));
            UiKit.DrawText(this, rd.Name, cx, r.Position.Y + 42, accent, 14, false, 1);
            var lines = UiKit.WrapText(rd.Desc ?? "", r.Size.X - 16, 12);
            float y = r.Position.Y + 66;
            for (int k = 0; k < lines.Count && k < 3; k++)
            {
                UiKit.DrawText(this, lines[k], cx, y, new Color(0.8f, 0.77f, 0.86f), 12, false, 1);
                y += 14;
            }
            if (hov) UiKit.DrawText(this, "点击选择", cx, r.Position.Y + 106, UiKit.Gold, 10, false, 1);
        }
        if (_choices.Count == 0)
            UiKit.DrawText(this, "暂无可选遗物", 320, 150, UiKit.Muted, 12, false, 1);
        UiKit.DrawText(this, _allowSkip ? "点击卡片选择 · Esc 放弃" : "点击卡片选择", 320, 272, UiKit.Muted, 10, false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position))
            {
                if (_allowSkip) Choose(null);
                AcceptEvent();
                return;
            }
            for (int i = 0; i < _choices.Count && i < 3; i++)
            {
                if (!_cardRects[i].HasPoint(mb.Position)) continue;
                Choose(_choices[i]);
                AcceptEvent();
                return;
            }
            AcceptEvent();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo && (k.PhysicalKeycode == Key.Escape || k.Keycode == Key.Escape))
        {
            if (_allowSkip) Choose(null);
            GetViewport().SetInputAsHandled();
        }
    }
}
