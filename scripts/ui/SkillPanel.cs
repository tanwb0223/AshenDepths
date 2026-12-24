using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Skill window: shows skills, levels and allows spending skill points.</summary>
public partial class SkillPanel : Control
{
    public Level Level;

    private readonly Rect2 _win = new(140, 48, 360, 244);
    private readonly Rect2[] _plusRects = new Rect2[3];
    private int _hoverPlus = -1;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 3; i++) _plusRects[i] = new Rect2(466, 104 + i * 52, 20, 18);
    }

    public void Bind(Level level) { Level = level; }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hp = -1;
        for (int i = 0; i < 3; i++)
            if (_plusRects[i].HasPoint(m)) hp = i;
        _hoverPlus = hp;
        QueueRedraw();
    }

    private static List<string> Wrap(string text, int maxChars)
    {
        var lines = new List<string>();
        for (int i = 0; i < text.Length; i += maxChars)
            lines.Add(text.Substring(i, Mathf.Min(maxChars, text.Length - i)));
        return lines;
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.42f));
        PanelKit.DrawWindow(this, _win, "技能");
        UiKit.DrawText(this, $"技能点：{data.SkillPoints}", 156, 78, data.SkillPoints > 0 ? UiKit.Green : UiKit.Muted, 12);

        var skills = DataRegistry.Skills;
        for (int i = 0; i < skills.Count && i < 3; i++)
        {
            var def = skills[i];
            int lvl = data.SkillLevel(def.Id);
            bool locked = lvl <= 0;
            float y = 104 + i * 52;

            DrawRect(new Rect2(152, y - 6, 336, 46), new Color(0.08f, 0.07f, 0.13f, 0.55f));
            var slot = new Rect2(156, y - 2, 34, 34);
            PanelKit.DrawSlot(this, slot, false);
            var icon = UiKit.Tex($"ui/{def.Icon}.png");
            DrawTextureRect(icon, new Rect2(slot.Position.X + 5, slot.Position.Y + 5, 24, 24), false, locked ? new Color(0.4f, 0.38f, 0.48f) : Colors.White);

            UiKit.DrawText(this, def.Name, 198, y - 2, locked ? UiKit.Muted : UiKit.Gold, 12);
            string lvlText = locked ? $"等级 {def.UnlockLevel} 解锁" : $"等级 {lvl}/10";
            UiKit.DrawText(this, lvlText, 198, y + 13, locked ? UiKit.Muted : UiKit.TextCol, 12);
            UiKit.DrawText(this, $"[{def.Key}]  消耗 {def.MpCost:0} 法力  冷却 {def.Cooldown:0.0}秒", 198, y + 27, UiKit.Muted, 12);

            var lines = def.Desc.Split('\n');
            for (int k = 0; k < lines.Length && k < 3; k++)
                UiKit.DrawText(this, lines[k], 322, y - 2 + k * 14, new Color(0.75f, 0.73f, 0.82f), 12);

            var pr = _plusRects[i];
            bool can = !locked && lvl < 10 && data.SkillPoints > 0;
            PanelKit.DrawSlot(this, pr, _hoverPlus == i && can);
            string plusTxt = locked ? "-" : lvl >= 10 ? "满" : "+";
            Color plusCol = can ? (_hoverPlus == i ? Colors.White : UiKit.Gold) : new Color(0.35f, 0.33f, 0.42f);
            UiKit.DrawText(this, plusTxt, pr.Position.X + 10, pr.Position.Y + 1, plusCol, 12, false, 1);
        }
        UiKit.DrawText(this, "消耗 1 点技能点提升技能等级（上限 10 级）", 320, 268, UiKit.Muted, 12, false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            var data = Game.I.Data;
            if (PanelKit.CloseRect(_win).HasPoint(mb.Position))
            {
                Game.I.Ui.CloseAllPanels();
                AcceptEvent();
                return;
            }
            for (int i = 0; i < 3 && i < DataRegistry.Skills.Count; i++)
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
