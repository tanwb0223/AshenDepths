using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Quest log (J): grouped quest list (main / side / class) + detail panel.</summary>
public partial class QuestLogPanel : Control
{
    private static readonly Rect2 Win = new(90, 36, 460, 288);
    private static readonly Rect2 ListRect = new(102, 66, 150, 232);
    private static readonly Rect2 DetailRect = new(262, 66, 276, 232);
    private const int RowH = 16;

    private readonly List<string> _rows = new(); // quest ids in display order
    private readonly List<(string header, Color color)> _rowInfo = new();
    private int _selected;
    private int _hoverRow = -1;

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
        _rowInfo.Clear();
        foreach (var group in new[] { "main", "side", "class" })
        {
            bool headerAdded = false;
            foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
            {
                if (q == null || q.Type != group) continue;
                string st = Story.QuestState(q.Id);
                if (st == "locked" || st == "available") continue;
                if (!headerAdded)
                {
                    string gname = group == "main" ? "主线" : group == "side" ? "支线" : "职业";
                    _rows.Add(null);
                    _rowInfo.Add((gname, UiKit.Gold));
                    headerAdded = true;
                }
                _rows.Add(q.Id);
                _rowInfo.Add((null, UiKit.TextCol));
            }
        }
        if (_selected >= _rows.Count) _selected = Math.Max(0, _rows.Count - 1);
    }

    private List<int> SelectableIndices()
    {
        var list = new List<int>();
        for (int i = 0; i < _rows.Count; i++) if (_rows[i] != null) list.Add(i);
        return list;
    }

    private void MoveSelection(int dir)
    {
        var sel = SelectableIndices();
        if (sel.Count == 0) return;
        int cur = sel.IndexOf(_selected);
        if (cur < 0) cur = 0;
        cur = (cur + dir + sel.Count) % sel.Count;
        _selected = sel[cur];
        AudioManager.I?.PlaySfx("ui_hover", -14f, 0.02f);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        RebuildRows();
        Vector2 m = GetLocalMousePosition();
        int hov = -1;
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i] == null) continue;
            var r = new Rect2(ListRect.Position.X, ListRect.Position.Y + 4 + i * RowH, ListRect.Size.X, RowH);
            if (r.HasPoint(m)) hov = i;
        }
        _hoverRow = hov;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        RebuildRows();
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.45f));
        PanelKit.DrawWindow(this, Win, "任务日志");

        // ---- left list ----
        DrawRect(ListRect, new Color(0.05f, 0.045f, 0.09f, 0.75f));
        DrawRect(new Rect2(ListRect.Position.X, ListRect.Position.Y, ListRect.Size.X, 1), new Color(0.26f, 0.23f, 0.38f, 0.8f));
        float ly = ListRect.Position.Y + 6;
        if (_rows.Count == 0)
        {
            UiKit.DrawText(this, "暂无任务。", ListRect.Position.X + 6, ly + 4, UiKit.Muted, 12);
            UiKit.DrawText(this, "去找营火旁的", ListRect.Position.X + 6, ly + 18, UiKit.Muted, 12);
            UiKit.DrawText(this, "守火人谈谈。", ListRect.Position.X + 6, ly + 32, UiKit.Muted, 12);
        }
        for (int i = 0; i < _rows.Count; i++)
        {
            float y = ListRect.Position.Y + 4 + i * RowH;
            if (_rows[i] == null)
            {
                var info = _rowInfo[i];
                UiKit.DrawText(this, info.header, ListRect.Position.X + 4, y, info.color, 12);
                DrawRect(new Rect2(ListRect.Position.X + 4, y + 14, ListRect.Size.X - 8, 1), new Color(0.25f, 0.22f, 0.35f, 0.6f));
                continue;
            }
            var q = DataRegistry.Quest(_rows[i]);
            if (q == null) continue;
            string st = Story.QuestState(q.Id);
            bool sel = i == _selected;
            bool hov = i == _hoverRow;
            var row = new Rect2(ListRect.Position.X + 1, y - 1, ListRect.Size.X - 2, RowH);
            if (sel) DrawRect(row, new Color(0.22f, 0.18f, 0.32f, 0.95f));
            else if (hov) DrawRect(row, new Color(0.12f, 0.1f, 0.19f, 0.8f));
            string icon = st == "done" ? "✓" : st == "ready" ? "?" : "◆";
            Color ic = st == "done" ? UiKit.Green : st == "ready" ? UiKit.Gold : new Color("#b0acc0");
            Color nc = st == "done" ? UiKit.Muted : (sel ? Colors.White : UiKit.TextCol);
            UiKit.DrawText(this, icon, ListRect.Position.X + 6, y, ic, 12);
            string name = q.Name;
            if (UiKit.TextSize(name, 12).X > ListRect.Size.X - 26)
                name = name.Substring(0, Mathf.Max(1, name.Length - 2));
            UiKit.DrawText(this, name, ListRect.Position.X + 20, y, nc, 12);
        }

        // ---- right detail ----
        DrawRect(DetailRect, new Color(0.05f, 0.045f, 0.09f, 0.75f));
        DrawRect(new Rect2(DetailRect.Position.X, DetailRect.Position.Y, DetailRect.Size.X, 1), new Color(0.26f, 0.23f, 0.38f, 0.8f));
        QuestDef qsel = _selected >= 0 && _selected < _rows.Count && _rows[_selected] != null ? DataRegistry.Quest(_rows[_selected]) : null;
        if (qsel == null)
        {
            UiKit.DrawText(this, "选择一个任务查看详情", DetailRect.Position.X + 10, DetailRect.Position.Y + 10, UiKit.Muted, 12);
        }
        else
        {
            DrawDetail(qsel);
        }

        UiKit.DrawText(this, "↑↓ 选择 · J / Esc 关闭", 320, Win.End.Y - 16, UiKit.Muted, 12, false, 1);
    }

    private void DrawDetail(QuestDef q)
    {
        string st = Story.QuestState(q.Id);
        float x = DetailRect.Position.X + 8;
        float y = DetailRect.Position.Y + 6;
        float maxW = DetailRect.Size.X - 16;
        UiKit.DrawText(this, q.Name, x, y, UiKit.Gold, 14);
        y += 16;
        string typeLabel = q.Type == "main" ? "主线" : q.Type == "side" ? "支线" : "职业任务";
        var giver = DataRegistry.Npc(q.Giver);
        UiKit.DrawText(this, $"{typeLabel} · {giver?.Name ?? q.Giver}", x, y, UiKit.Muted, 10);
        y += 14;
        // description wrapped to 4 lines
        var lines = UiKit.WrapText(q.Desc ?? q.Summary ?? "", maxW, 12);
        for (int i = 0; i < lines.Count && i < 4; i++)
        {
            UiKit.DrawText(this, lines[i], x, y, UiKit.TextCol, 12);
            y += 13;
        }
        y += 3;
        // objectives
        for (int i = 0; i < q.Objectives.Count; i++)
        {
            var od = q.Objectives[i];
            if (od == null) continue;
            int prog = Story.ObjectiveProgress(q, i, od);
            int need = Math.Max(1, od.Count);
            bool done = st == "done" || prog >= need;
            string mark = done ? "✓" : "○";
            Color mc = done ? UiKit.Green : UiKit.TextCol;
            string text = od.Desc ?? od.Type;
            if (od.Type == "equip" || od.Type == "skill" || od.Type == "level" || od.Type == "boss" || od.Type == "depth" || od.Type == "kill" || od.Type == "craft" || od.Type == "socket" || od.Type == "shop_buy" || od.Type == "talk")
                text += $" ({prog}/{need})";
            UiKit.DrawText(this, mark, x, y, mc, 12);
            UiKit.DrawText(this, text, x + 12, y, mc, 12);
            y += 13;
        }
        y += 2;
        // rewards
        var rw = q.Rewards;
        string rs = "";
        if (rw != null)
        {
            if (rw.Gold > 0) rs += $"金币 {rw.Gold}  ";
            if (rw.Embers > 0) rs += $"灰烬 {rw.Embers}  ";
            if (rw.Xp > 0) rs += $"经验 {rw.Xp}  ";
            if (rw.Potions > 0) rs += $"药水 {rw.Potions}  ";
            if (rw.SkillPoints > 0) rs += $"技能点 {rw.SkillPoints}  ";
            if (rw.StatPoints > 0) rs += $"属性点 {rw.StatPoints}  ";
        }
        if (!string.IsNullOrEmpty(rs))
        {
            UiKit.DrawText(this, "奖励：" + rs.Trim(), x, y, new Color("#c8c4b8"), 12);
            y += 13;
        }
        if (rw?.Items != null && rw.Items.Count > 0)
        {
            string its = "";
            foreach (var it in rw.Items)
            {
                string rn = it.Rarity == "rare" ? "稀有" : it.Rarity == "magic" ? "魔法" : "";
                its += (it.Kind == "random_unique" ? "随机独特" : rn + "装备") + " ";
            }
            UiKit.DrawText(this, "物品：" + its.Trim(), x, y, new Color("#c8c4b8"), 12);
            y += 13;
        }
        if (rw?.Uniques != null && rw.Uniques.Count > 0)
        {
            string us = "";
            foreach (var uid in rw.Uniques)
            {
                if (DataRegistry.UniqueMap.TryGetValue(uid, out var ud)) us += ud.Name + " ";
            }
            UiKit.DrawText(this, "独特：" + us.Trim(), x, y, new Color("#d8a0ff"), 12);
            y += 13;
        }
        // status tag
        string status = st == "done" ? "已完成" : st == "ready" ? "可交付" : "进行中";
        Color sc = st == "done" ? UiKit.Green : st == "ready" ? UiKit.Gold : UiKit.TextCol;
        UiKit.DrawText(this, $"状态：{status}", x, DetailRect.End.Y - 14, sc, 12);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo)
        {
            Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            if (key == Key.J || key == Key.Escape) { Close(); GetViewport().SetInputAsHandled(); return; }
            if (key == Key.Up) { MoveSelection(-1); GetViewport().SetInputAsHandled(); return; }
            if (key == Key.Down) { MoveSelection(1); GetViewport().SetInputAsHandled(); return; }
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position)) { Close(); AcceptEvent(); return; }
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] == null) continue;
                var r = new Rect2(ListRect.Position.X, ListRect.Position.Y + 4 + i * RowH, ListRect.Size.X, RowH);
                if (r.HasPoint(mb.Position))
                {
                    _selected = i;
                    AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
            }
            AcceptEvent();
        }
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
    }
}
