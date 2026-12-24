using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Skill window: shows skills, levels and allows spending skill points.</summary>
public partial class SkillPanel : Control
{
    public Level Level;

    private const int MaxVisibleRows = 6;
    private const int RowH = 36;
    private const int WinW = 400;
    private static readonly Vector2 WinPos = new(120, 20);
    private Rect2[] _plusRects = System.Array.Empty<Rect2>();
    private Rect2[] _rowRects = System.Array.Empty<Rect2>();
    private int _hoverPlus = -1;
    private int _hoverRow = -1;
    private bool _hoverReset;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        // Rows are laid out from data/skills.json (no hardcoded slot count).
        int n = Mathf.Clamp(DataRegistry.Skills.Count, 1, MaxVisibleRows);
        _rowRects = new Rect2[n];
        _plusRects = new Rect2[n];
        for (int i = 0; i < n; i++)
        {
            float y = 80 + i * RowH;
            _rowRects[i] = new Rect2(WinPos.X + 12, y - 4, WinW - 24, RowH - 4);
            _plusRects[i] = new Rect2(WinPos.X + WinW - 38, y + 6, 20, 18);
        }
    }

    public void Bind(Level level) { Level = level; }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hp = -1, hr = -1;
        for (int i = 0; i < _plusRects.Length; i++)
        {
            if (_plusRects[i].HasPoint(m)) hp = i;
            if (_rowRects[i].HasPoint(m)) hr = i;
        }
        _hoverPlus = hp;
        _hoverRow = hr;
        _hoverReset = ResetRect().HasPoint(m);
        QueueRedraw();
    }

    private Rect2 CurrentWindow()
    {
        int rows = Mathf.Max(1, _rowRects.Length);
        return new Rect2(WinPos, new Vector2(WinW, 74 + rows * RowH + 26));
    }

    private Rect2 ResetRect()
    {
        var win = CurrentWindow();
        return new Rect2(win.Position.X + 16, win.End.Y - 26, 196, 20);
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.42f));
        var skills = DataRegistry.Skills;
        var win = CurrentWindow();
        PanelKit.DrawWindow(this, win, "技能");
        UiKit.DrawText(this, $"技能点：{data.SkillPoints}", win.Position.X + 16, 52, data.SkillPoints > 0 ? UiKit.Green : UiKit.Muted, 12);
        UiKit.DrawText(this, "消耗 1 点提升技能等级（上限 10 级）", win.End.X - 10, 52, UiKit.Muted, 12, false, 2);

        int rows = _rowRects.Length;
        for (int i = 0; i < skills.Count && i < rows; i++)
        {
            var def = skills[i];
            int lvl = data.SkillLevel(def.Id);
            bool locked = lvl <= 0;
            float y = 80 + i * RowH;
            float rx = win.Position.X + 12;

            bool hov = _hoverRow == i;
            var rowRect = _rowRects[i];
            DrawRect(rowRect, hov ? new Color(0.12f, 0.1f, 0.19f, 0.8f) : new Color(0.08f, 0.07f, 0.13f, 0.55f));
            DrawRect(new Rect2(rowRect.Position.X, rowRect.Position.Y, rowRect.Size.X, 1), new Color(0.22f, 0.2f, 0.32f, 0.8f));
            var slot = new Rect2(rx + 4, y + 2, 26, 26);
            PanelKit.DrawSlot(this, slot, false);
            var icon = UiKit.Tex($"ui/{def.Icon}.png");
            DrawTextureRect(icon, new Rect2(slot.Position.X + 1, slot.Position.Y + 1, 24, 24), false, locked ? new Color(0.4f, 0.38f, 0.48f) : Colors.White);

            UiKit.DrawText(this, def.Name, rx + 36, y - 2, locked ? UiKit.Muted : UiKit.Gold, 12);
            string lvlText = locked ? $"Lv{def.UnlockLevel}解锁" : $"Lv{lvl}/10";
            UiKit.DrawText(this, lvlText, rx + 158, y - 2, locked ? UiKit.Muted : UiKit.TextCol, 12, false, 2);
            UiKit.DrawText(this, $"[{def.Key}] {def.MpCost:0}法力 {def.Cooldown:0.0}秒", rx + 36, y + 12, UiKit.Muted, 12);

            var lines = def.Desc.Split('\n');
            for (int k = 0; k < lines.Length && k < 2; k++)
                UiKit.DrawText(this, lines[k], rx + 168, y - 2 + k * 13, new Color(0.75f, 0.73f, 0.82f), 12);

            var pr = _plusRects[i];
            bool can = !locked && lvl < 10 && data.SkillPoints > 0;
            PanelKit.DrawSlot(this, pr, _hoverPlus == i && can);
            string plusTxt = locked ? "-" : lvl >= 10 ? "满" : "+";
            Color plusCol = can ? (_hoverPlus == i ? Colors.White : UiKit.Gold) : new Color(0.35f, 0.33f, 0.42f);
            UiKit.DrawText(this, plusTxt, pr.Position.X + 10, pr.Position.Y + 1, plusCol, 12, false, 1);
        }
        int respecCost = SaveData.RespecCost(data.Level);
        bool canReset = data.RefundableSkillPoints() > 0;
        bool afford = data.Gold >= respecCost;
        var rr = ResetRect();
        PanelKit.DrawSlot(this, rr, _hoverReset && canReset);
        UiKit.DrawText(this, $"重置技能点（{respecCost} 金）", rr.Position.X + rr.Size.X / 2f, rr.Position.Y + 4,
            canReset ? (afford ? (_hoverReset ? Colors.White : UiKit.Gold) : UiKit.Red) : UiKit.Muted, 12, false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            var data = Game.I.Data;
            if (PanelKit.CloseRect(CurrentWindow()).HasPoint(mb.Position))
            {
                Game.I.Ui.CloseAllPanels();
                AcceptEvent();
                return;
            }
            for (int i = 0; i < _plusRects.Length && i < DataRegistry.Skills.Count; i++)
            {
                if (!_plusRects[i].HasPoint(mb.Position)) continue;
                var def = DataRegistry.Skills[i];
                int lvl = data.SkillLevel(def.Id);
                if (lvl <= 0 || lvl >= 10 || data.SkillPoints <= 0)
                {
                    AudioManager.I?.PlaySfx("error", -10f);
                    break;
                }
                data.SkillPoints--;
                data.Skills[def.Id] = lvl + 1;
                AudioManager.I?.PlaySfx("equip", -5f);
                break;
            }
            if (ResetRect().HasPoint(mb.Position))
            {
                int refund = data.RefundableSkillPoints();
                if (refund <= 0)
                {
                    Game.I.Notify("没有已投入的技能点可重置。", UiKit.Muted);
                    AudioManager.I?.PlaySfx("error", -10f);
                }
                else
                {
                    int cost = SaveData.RespecCost(data.Level);
                    if (data.Gold < cost)
                    {
                        Game.I.Notify($"金币不足（需要 {cost}）。", UiKit.Red);
                        AudioManager.I?.PlaySfx("error", -10f);
                    }
                    else
                    {
                        data.Gold -= cost;
                        int back = data.ResetSkills();
                        AudioManager.I?.PlaySfx("equip", -5f);
                        Game.I.Notify($"已重置技能点，返还 {back} 点（保留已解锁技能 1 级，消耗 {cost} 金币）。", UiKit.Gold);
                    }
                }
                AcceptEvent();
                return;
            }
            AcceptEvent();
        }
    }
}
