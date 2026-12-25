using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Skill hotkey configuration panel: per-class list of active/summon skills with their bound key.
/// Click a key box and press a new key (1-0 / F1-F8) to rebind; conflicts swap the two skills.
/// Bindings persist in settings.cfg via <see cref="GameSettings.SkillKeys"/>.
/// </summary>
public partial class HotkeyPanel : Control
{
    private static readonly Rect2 Win = new(40, 30, 560, 300);
    private static readonly Rect2[] TabRects = { new(50, 76, 174, 22), new(233, 76, 174, 22), new(416, 76, 174, 22) };
    private const int ColW = 268, RowH = 34;
    private static readonly Vector2 GridOrigin = new(50, 106);
    private static readonly Rect2 ResetRect = new(50, Win.End.Y - 32, 132, 22);
    private static readonly Rect2 CloseBtnRect = new(368, Win.End.Y - 32, 132, 22);

    private readonly List<SkillDef> _skills = new();
    private Rect2[] _rowRects = System.Array.Empty<Rect2>();
    private Rect2[] _keyRects = System.Array.Empty<Rect2>();
    private int _classIndex;
    private int _hoverRow = -1;
    private int _listening = -1;
    private bool _hoverReset, _hoverClose;
    private float _t;
    private System.Action _onClose;

    public int ClassIndex => _classIndex;
    public int ListeningRow => _listening;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    public void Open(System.Action onClose = null)
    {
        _onClose = onClose;
        _listening = -1;
        _hoverRow = -1;
        // start on the class of the active character when there is one
        string cid = Game.I?.Data?.ClassId ?? "warrior";
        _classIndex = 0;
        for (int i = 0; i < DataRegistry.Classes.Count && i < 3; i++)
            if (DataRegistry.Classes[i].Id == cid) _classIndex = i;
        RebuildRows();
        Visible = true;
        QueueRedraw();
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        _listening = -1;
        GameSettings.Save();
        var cb = _onClose;
        _onClose = null;
        cb?.Invoke();
    }

    public void SelectClassTab(int index)
    {
        _classIndex = Mathf.Clamp(index, 0, Mathf.Max(0, Mathf.Min(3, DataRegistry.Classes.Count) - 1));
        _listening = -1;
        RebuildRows();
        QueueRedraw();
    }

    private void RebuildRows()
    {
        _skills.Clear();
        var cls = _classIndex >= 0 && _classIndex < DataRegistry.Classes.Count ? DataRegistry.Classes[_classIndex] : null;
        if (cls != null) _skills.AddRange(DataRegistry.ActiveSkills(cls.Id));
        _rowRects = new Rect2[_skills.Count];
        _keyRects = new Rect2[_skills.Count];
        for (int i = 0; i < _skills.Count; i++)
        {
            int col = i / 5;
            int row = i % 5;
            float x = GridOrigin.X + col * (ColW + 24);
            float y = GridOrigin.Y + row * RowH;
            _rowRects[i] = new Rect2(x, y, ColW, RowH - 4);
            _keyRects[i] = new Rect2(x + ColW - 46, y + 2, 42, 24);
        }
    }

    private ClassDef CurrentClass => _classIndex >= 0 && _classIndex < DataRegistry.Classes.Count ? DataRegistry.Classes[_classIndex] : null;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hr = -1;
        for (int i = 0; i < _rowRects.Length; i++) if (_rowRects[i].HasPoint(m)) hr = i;
        _hoverRow = hr;
        _hoverReset = ResetRect.HasPoint(m);
        _hoverClose = CloseBtnRect.HasPoint(m);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.72f));
        PanelKit.DrawWindow(this, Win, "技能快捷键");

        // class tabs
        for (int i = 0; i < DataRegistry.Classes.Count && i < 3; i++)
        {
            var cls = DataRegistry.Classes[i];
            var r = TabRects[i];
            bool sel = i == _classIndex;
            DrawRect(r, sel ? new Color(0.2f, 0.16f, 0.3f, 0.95f) : new Color(0.07f, 0.06f, 0.12f, 0.85f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 2), sel ? UiKit.Gold : new Color(0.35f, 0.3f, 0.46f, 0.8f));
            DrawRect(new Rect2(r.Position.X, r.End.Y - 1, r.Size.X, 1), new Color(0.08f, 0.07f, 0.12f, 0.9f));
            UiKit.DrawText(this, cls.Name, r.Position.X + r.Size.X / 2f, r.Position.Y + 5, sel ? Colors.White : UiKit.Muted, 12, false, 1);
        }

        // skill rows
        for (int i = 0; i < _skills.Count; i++)
        {
            var def = _skills[i];
            var r = _rowRects[i];
            bool hov = _hoverRow == i;
            bool listening = _listening == i;
            DrawRect(r, listening ? new Color(0.22f, 0.17f, 0.12f, 0.9f) : (hov ? new Color(0.12f, 0.1f, 0.19f, 0.85f) : new Color(0.07f, 0.065f, 0.12f, 0.62f)));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), new Color(0.21f, 0.19f, 0.31f, 0.8f));
            UiKit.DrawText(this, def.Name, r.Position.X + 6, r.Position.Y + 6, UiKit.Gold, 12);
            string kind = def.Kind == "summon" ? "召唤" : "主动";
            UiKit.DrawText(this, kind, r.Position.X + 104, r.Position.Y + 6, UiKit.Muted, 10);
            var kr = _keyRects[i];
            PanelKit.DrawSlot(this, kr, hov || listening);
            string keyTxt = listening ? "…" : GameSettings.SkillKey(def);
            Color kc = listening ? Colors.White : (string.IsNullOrEmpty(keyTxt) ? UiKit.Muted : UiKit.Gold);
            UiKit.DrawText(this, keyTxt, kr.Position.X + kr.Size.X / 2f, kr.Position.Y + 5, kc, 12, false, 1);
        }
        if (_skills.Count == 0)
            UiKit.DrawText(this, "该职业没有可绑定快捷键的技能", 320, 160, UiKit.Muted, 12, false, 1);

        // footer buttons
        PanelKit.DrawSlot(this, ResetRect, _hoverReset);
        UiKit.DrawText(this, "恢复默认快捷键", ResetRect.Position.X + ResetRect.Size.X / 2f, ResetRect.Position.Y + 4, _hoverReset ? Colors.White : UiKit.TextCol, 12, false, 1);
        PanelKit.DrawSlot(this, CloseBtnRect, _hoverClose);
        UiKit.DrawText(this, "完成", CloseBtnRect.Position.X + CloseBtnRect.Size.X / 2f, CloseBtnRect.Position.Y + 4, _hoverClose ? Colors.White : UiKit.Gold, 12, false, 1);

        string hint = _listening >= 0
            ? "请按下新按键（1-0 / F1-F8）· Esc 取消绑定"
            : "点击按键框后按新键 · 冲突按键自动互换 · 设置自动保存";
        UiKit.DrawText(this, hint, 320, Win.End.Y - 58, _listening >= 0 ? UiKit.Gold : UiKit.Muted, 10, false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position)) { Close(); AcceptEvent(); return; }
            if (CloseBtnRect.HasPoint(mb.Position)) { AudioManager.I?.PlaySfx("ui_click", -8f); Close(); AcceptEvent(); return; }
            if (ResetRect.HasPoint(mb.Position))
            {
                GameSettings.ResetSkillKeys();
                _listening = -1;
                AudioManager.I?.PlaySfx("ui_click", -8f);
                Game.I.Notify("已恢复默认技能快捷键。", UiKit.Gold);
                QueueRedraw();
                AcceptEvent();
                return;
            }
            for (int i = 0; i < 3 && i < DataRegistry.Classes.Count; i++)
            {
                if (TabRects[i].HasPoint(mb.Position))
                {
                    SelectClassTab(i);
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                    AcceptEvent();
                    return;
                }
            }
            for (int i = 0; i < _keyRects.Length; i++)
            {
                if (_keyRects[i].HasPoint(mb.Position) || _rowRects[i].HasPoint(mb.Position))
                {
                    _listening = _listening == i ? -1 : i;
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
            }
            _listening = -1;
            AcceptEvent();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is not InputEventKey k || !k.Pressed || k.Echo) return;
        Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
        if (key == Key.Escape)
        {
            if (_listening >= 0) _listening = -1;
            else Close();
            GetViewport().SetInputAsHandled();
            QueueRedraw();
            return;
        }
        if (_listening < 0 || _listening >= _skills.Count) return;
        string label = DataRegistry.KeyToString(key);
        if (string.IsNullOrEmpty(label) || !GameSettings.IsBindableKey(label))
        {
            Game.I.Notify("该按键不可绑定，请使用 1-9、0 或 F1-F8。", UiKit.Red);
            AudioManager.I?.PlaySfx("error", -8f);
            GetViewport().SetInputAsHandled();
            return;
        }
        var def = _skills[_listening];
        string clsId = CurrentClass?.Id ?? def.ClassId;
        GameSettings.BindSkillKey(clsId, def.Id, label);
        _listening = -1;
        AudioManager.I?.PlaySfx("equip", -6f);
        Game.I.Notify($"{def.Name} 快捷键已设为 [{label}]。", UiKit.Gold);
        QueueRedraw();
        GetViewport().SetInputAsHandled();
    }
}
