using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Skill window: shows skills, levels and allows spending skill points.</summary>
public partial class SkillPanel : Control
{
    public Level Level;

    private const int MaxRows = 6;
    private readonly Rect2 _win = new(120, 20, 400, 326);
    private readonly Rect2[] _plusRects = new Rect2[MaxRows];
    private readonly Rect2[] _rowRects = new Rect2[MaxRows];
    private int _hoverPlus = -1;
    private int _hoverRow = -1;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < MaxRows; i++)
        {
            float y = 84 + i * 40;
            _rowRects[i] = new Rect2(132, y - 4, 376, 38);
            _plusRects[i] = new Rect2(482, y + 8, 20, 18);
        }
    }

    public void Bind(Level level) { Level = level; }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hp = -1, hr = -1;
        for (int i = 0; i < MaxRows; i++)
        {
            if (_plusRects[i].HasPoint(m)) hp = i;
            if (_rowRects[i].HasPoint(m)) hr = i;
        }
        _hoverPlus = hp;
        _hoverRow = hr;
        QueueRedraw();
    }

    private Rect2 CurrentWindow()
    {
        int rows = Mathf.Clamp(DataRegistry.Skills.Count, 1, MaxRows);
        return new Rect2(_win.Position, new Vector2(_win.Size.X, 74 + rows * 40 + 28));
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.42f));
        var skills = DataRegistry.Skills;
        var win = CurrentWindow();
        PanelKit.DrawWindow(this, win, "技能");
        UiKit.DrawText(this, $"技能点：{data.SkillPoints}", 136, 52, data.SkillPoints > 0 ? UiKit.Green : UiKit.Muted, 12);

        for (int i = 0; i < skills.Count && i < MaxRows; i++)
        {
            var def = skills[i];
            int lvl = data.SkillLevel(def.Id);
            bool locked = lvl <= 0;
            float y = 84 + i * 40;

            bool hov = _hoverRow == i;
            DrawRect(new Rect2(132, y - 4, 376, 38), hov ? new Color(0.12f, 0.1f, 0.19f, 0.8f) : new Color(0.08f, 0.07f, 0.13f, 0.55f));
            DrawRect(new Rect2(132, y - 4, 376, 1), new Color(0.22f, 0.2f, 0.32f, 0.8f));
            var slot = new Rect2(136, y, 30, 30);
            PanelKit.DrawSlot(this, slot, false);
            var icon = UiKit.Tex($"ui/{def.Icon}.png");
            DrawTextureRect(icon, new Rect2(slot.Position.X + 3, slot.Position.Y + 3, 24, 24), false, locked ? new Color(0.4f, 0.38f, 0.48f) : Colors.White);

            UiKit.DrawText(this, def.Name, 174, y - 1, locked ? UiKit.Muted : UiKit.Gold, 12);
            string lvlText = locked ? $"等级 {def.UnlockLevel} 解锁" : $"等级 {lvl}/10";
            UiKit.DrawText(this, lvlText, 174, y + 12, locked ? UiKit.Muted : UiKit.TextCol, 12);
            UiKit.DrawText(this, $"[{def.Key}]  {def.MpCost:0} 法力  {def.Cooldown:0.0}秒", 236, y + 12, UiKit.Muted, 12);

            var lines = def.Desc.Split('\n');
            for (int k = 0; k < lines.Length && k < 2; k++)
                UiKit.DrawText(this, lines[k], 236, y - 1 + k * 12, new Color(0.75f, 0.73f, 0.82f), 12);

            var pr = _plusRects[i];
            bool can = !locked && lvl < 10 && data.SkillPoints > 0;
            PanelKit.DrawSlot(this, pr, _hoverPlus == i && can);
            string plusTxt = locked ? "-" : lvl >= 10 ? "满" : "+";
            Color plusCol = can ? (_hoverPlus == i ? Colors.White : UiKit.Gold) : new Color(0.35f, 0.33f, 0.42f);
            UiKit.DrawText(this, plusTxt, pr.Position.X + 10, pr.Position.Y + 1, plusCol, 12, false, 1);
        }
        UiKit.DrawText(this, "消耗 1 点技能点提升技能等级（上限 10 级）", 320, win.End.Y - 14, UiKit.Muted, 12, false, 1);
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
            for (int i = 0; i < MaxRows && i < DataRegistry.Skills.Count; i++)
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
            AcceptEvent();
        }
    }
}
