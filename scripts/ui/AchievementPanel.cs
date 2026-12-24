using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Achievements panel (U): category tabs, unlocked/locked list, progress and reward summary.</summary>
public partial class AchievementPanel : Control
{
    private static readonly Rect2 Win = new(28, 8, 584, 344);
    private const int RowH = 17;
    private static readonly Rect2 ListRect = new(38, 70, 320, 264);
    private static readonly Rect2 DetailRect = new(366, 70, 236, 264);
    private static readonly Rect2[] CatRects = BuildCatRects();
    private const int VisibleRows = 15;

    private string _category = "combat";
    private int _selected;
    private int _scroll;
    private int _hoverRow = -1, _hoverCat = -1;
    private List<AchievementDef> _rows = new();

    private static Rect2[] BuildCatRects()
    {
        var arr = new Rect2[9];
        for (int i = 0; i < 9; i++) arr[i] = new Rect2(40 + i * 62, 44, 60, 18);
        return arr;
    }

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    private void RebuildRows()
    {
        _rows.Clear();
        foreach (var a in DataRegistry.Achievements)
            if (a != null && a.Category == _category) _rows.Add(a);
        if (_selected >= _rows.Count) _selected = Mathf.Max(0, _rows.Count - 1);
        if (_scroll > Mathf.Max(0, _rows.Count - VisibleRows)) _scroll = Mathf.Max(0, _rows.Count - VisibleRows);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        RebuildRows();
        Vector2 m = GetLocalMousePosition();
        int hov = -1, hc = -1;
        for (int i = 0; i < 9; i++)
            if (CatRects[i].HasPoint(m)) hc = i;
        for (int i = 0; i < VisibleRows && _scroll + i < _rows.Count; i++)
        {
            var r = new Rect2(ListRect.Position.X, ListRect.Position.Y + i * RowH, ListRect.Size.X, RowH - 1);
            if (r.HasPoint(m)) hov = _scroll + i;
        }
        _hoverCat = hc;
        _hoverRow = hov;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        RebuildRows();
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.45f));
        PanelKit.DrawWindow(this, Win, "成就");
        int unlocked = Achievements.UnlockedCount();
        int total = DataRegistry.Achievements.Count;
        UiKit.DrawText(this, $"已完成 {unlocked}/{total}", Win.End.X - 40, 14, UiKit.Gold, 12, false, 2);

        // category tabs
        for (int i = 0; i < Achievements.CategoryOrder.Length && i < 9; i++)
        {
            string cat = Achievements.CategoryOrder[i];
            var r = CatRects[i];
            bool sel = cat == _category;
            bool hov = _hoverCat == i;
            DrawRect(r, sel ? new Color(0.28f, 0.22f, 0.14f, 0.95f) : (hov ? new Color(0.14f, 0.12f, 0.22f, 0.9f) : new Color(0.07f, 0.06f, 0.12f, 0.85f)));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), sel ? UiKit.Gold : new Color(0.25f, 0.22f, 0.36f, 0.8f));
            string cname = Achievements.CategoryName(cat);
            if (UiKit.TextSize(cname, 12).X > r.Size.X - 6) cname = cname.Substring(0, 3);
            UiKit.DrawText(this, cname, r.Position.X + r.Size.X / 2f, r.Position.Y + 3, sel ? Colors.White : (hov ? UiKit.TextCol : UiKit.Muted), 12, false, 1);
        }

        // list
        DrawRect(ListRect, new Color(0.05f, 0.045f, 0.09f, 0.75f));
        DrawRect(new Rect2(ListRect.Position.X, ListRect.Position.Y, ListRect.Size.X, 1), new Color(0.26f, 0.23f, 0.38f, 0.8f));
        if (_rows.Count == 0)
            UiKit.DrawText(this, "该分类暂无成就", ListRect.Position.X + 8, ListRect.Position.Y + 8, UiKit.Muted, 12);
        for (int i = 0; i < VisibleRows && _scroll + i < _rows.Count; i++)
        {
            int idx = _scroll + i;
            var a = _rows[idx];
            bool done = Achievements.IsUnlocked(a.Id);
            bool sel = idx == _selected;
            bool hov = idx == _hoverRow;
            float y = ListRect.Position.Y + 4 + i * RowH;
            var row = new Rect2(ListRect.Position.X + 2, y - 1, ListRect.Size.X - 4, RowH);
            if (sel) DrawRect(row, new Color(0.22f, 0.18f, 0.32f, 0.95f));
            else if (hov) DrawRect(row, new Color(0.12f, 0.1f, 0.19f, 0.8f));
            UiKit.DrawText(this, done ? "★" : "☆", ListRect.Position.X + 6, y, done ? UiKit.Gold : UiKit.Muted, 12);
            string nm = a.Name;
            if (UiKit.TextSize(nm, 12).X > 130) nm = nm.Substring(0, Mathf.Max(1, nm.Length - 2));
            UiKit.DrawText(this, nm, ListRect.Position.X + 20, y, done ? UiKit.Gold : UiKit.TextCol, 12);
            int prog = Achievements.Progress(a.Id);
            int tgt = Mathf.Max(1, a.Target);
            string pt = a.Kind == "flag" ? (done ? "已完成" : "未完成") : $"{prog}/{tgt}";
            Color pc = done ? UiKit.Green : UiKit.Muted;
            UiKit.DrawText(this, pt, ListRect.Position.X + ListRect.Size.X - 8, y, pc, 12, false, 2);
        }
        if (_rows.Count > VisibleRows)
            UiKit.DrawText(this, $"{_scroll + 1}-{Mathf.Min(_rows.Count, _scroll + VisibleRows)}/{_rows.Count}", ListRect.Position.X + ListRect.Size.X - 6, ListRect.End.Y - 13, UiKit.Muted, 10, false, 2);

        // detail
        DrawRect(DetailRect, new Color(0.05f, 0.045f, 0.09f, 0.75f));
        DrawRect(new Rect2(DetailRect.Position.X, DetailRect.Position.Y, DetailRect.Size.X, 1), new Color(0.26f, 0.23f, 0.38f, 0.8f));
        if (_selected >= 0 && _selected < _rows.Count)
        {
            var a = _rows[_selected];
            bool done = Achievements.IsUnlocked(a.Id);
            float x = DetailRect.Position.X + 8;
            float y = DetailRect.Position.Y + 8;
            float w = DetailRect.Size.X - 16;
            UiKit.DrawText(this, a.Name, x, y, UiKit.Gold, 14); y += 18;
            var dl = UiKit.WrapText(a.Desc ?? "", w, 12);
            for (int k = 0; k < dl.Count && k < 4; k++) { UiKit.DrawText(this, dl[k], x, y, UiKit.TextCol, 12); y += 13; }
            y += 6;
            int prog = Achievements.Progress(a.Id);
            int tgt = Mathf.Max(1, a.Target);
            UiKit.DrawText(this, done ? "状态：已解锁" : "状态：未解锁", x, y, done ? UiKit.Green : UiKit.Muted, 12); y += 16;
            if (a.Kind != "flag")
            {
                UiKit.DrawText(this, $"进度：{prog}/{tgt}", x, y, UiKit.TextCol, 12); y += 14;
                float frac = Mathf.Clamp(prog / (float)tgt, 0f, 1f);
                float bw = w - 4;
                DrawRect(new Rect2(x - 1, y - 1, bw + 2, 8), new Color("#0a0810"));
                DrawRect(new Rect2(x, y, bw, 6), new Color("#1c1830"));
                DrawRect(new Rect2(x, y, bw * frac, 6), done ? UiKit.Gold : new Color("#7c6ad8"));
                y += 16;
            }
            if (a.Reward != null && (a.Reward.Gold > 0 || a.Reward.Embers > 0))
            {
                string rs = "奖励：";
                if (a.Reward.Gold > 0) rs += $"金币 {a.Reward.Gold}  ";
                if (a.Reward.Embers > 0) rs += $"灰烬 {a.Reward.Embers}";
                UiKit.DrawText(this, rs, x, y, new Color("#c8c4b8"), 12);
            }
        }
        else
        {
            UiKit.DrawText(this, "选择一个成就查看详情", DetailRect.Position.X + 8, DetailRect.Position.Y + 8, UiKit.Muted, 12);
        }

        UiKit.DrawText(this, "U / Esc 关闭 · 点击分类切换 · ↑↓ 选择", 320, Win.End.Y - 16, UiKit.Muted, 12, false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position)) { Close(); AcceptEvent(); return; }
            for (int i = 0; i < 9; i++)
            {
                if (!CatRects[i].HasPoint(mb.Position)) continue;
                string cat = Achievements.CategoryOrder[i];
                if (cat != _category)
                {
                    _category = cat;
                    _selected = 0;
                    _scroll = 0;
                    AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            for (int i = 0; i < VisibleRows && _scroll + i < _rows.Count; i++)
            {
                var r = new Rect2(ListRect.Position.X, ListRect.Position.Y + i * RowH, ListRect.Size.X, RowH - 1);
                if (r.HasPoint(mb.Position))
                {
                    _selected = _scroll + i;
                    AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
            }
            AcceptEvent();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo)
        {
            Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            if (key == Key.U || key == Key.Escape) { Close(); GetViewport().SetInputAsHandled(); return; }
            if (key == Key.Up || key == Key.Down)
            {
                if (_rows.Count == 0) return;
                _selected = (_selected + (key == Key.Up ? -1 : 1) + _rows.Count) % _rows.Count;
                if (_selected < _scroll) _scroll = _selected;
                if (_selected >= _scroll + VisibleRows) _scroll = _selected - VisibleRows + 1;
                AudioManager.I?.PlaySfx("ui_hover", -14f, 0.02f);
                QueueRedraw();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
    }
}
