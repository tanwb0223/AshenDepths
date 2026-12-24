using Godot;

namespace AshenDepths;

/// <summary>Character sheet: attributes, stat point allocation and derived stats.</summary>
public partial class CharacterPanel : Control
{
    public Level Level;

    private readonly Rect2 _win = new(160, 42, 320, 268);
    private readonly Rect2[] _plusRects = new Rect2[4];
    private int _hoverPlus = -1;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 4; i++) _plusRects[i] = new Rect2(250, 136 + i * 20 - 1, 18, 16);
    }

    public void Bind(Level level) { Level = level; }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hp = -1;
        for (int i = 0; i < 4; i++)
            if (_plusRects[i].HasPoint(m)) hp = i;
        _hoverPlus = hp;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        var stats = data.ComputeStats();
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.42f));
        PanelKit.DrawWindow(this, _win, "角色");

        // ---- left column ----
        UiKit.DrawText(this, $"等级 {data.Level}", 176, 76, UiKit.Gold, 12);
        UiKit.DrawText(this, $"经验 {data.Xp}/{SaveData.XpToNext(data.Level)}", 176, 90, UiKit.Muted, 12);
        int need = SaveData.XpToNext(data.Level);
        DrawRect(new Rect2(175, 106, 132, 6), new Color("#0a0810"));
        DrawRect(new Rect2(176, 107, 130, 4), new Color("#1c1830"));
        DrawRect(new Rect2(176, 107, 130 * Mathf.Clamp(data.Xp / (float)need, 0f, 1f), 4), new Color("#7c6ad8"));

        UiKit.DrawText(this, $"属性点：{data.StatPoints}", 176, 118, data.StatPoints > 0 ? UiKit.Green : UiKit.Muted, 12);

        string[] names = { "力量", "敏捷", "体能", "精力" };
        float[] baseVals = { data.Strength, data.Dexterity, data.Vitality, data.Energy };
        float[] totalVals = { stats.Strength, stats.Dexterity, stats.Vitality, stats.Energy };
        for (int i = 0; i < 4; i++)
        {
            float y = 136 + i * 20;
            UiKit.DrawText(this, names[i], 176, y, UiKit.TextCol, 12);
            UiKit.DrawText(this, ((int)totalVals[i]).ToString(), 228, y, Colors.White, 12, false, 2);
            float bonus = totalVals[i] - baseVals[i];
            if (bonus > 0.5f) UiKit.DrawText(this, $"+{(int)bonus}", 234, y, UiKit.Green, 12);
            var pr = _plusRects[i];
            PanelKit.DrawSlot(this, pr, _hoverPlus == i && data.StatPoints > 0);
            UiKit.DrawText(this, "+", pr.Position.X + 9, pr.Position.Y + 1, data.StatPoints > 0 ? (_hoverPlus == i ? Colors.White : UiKit.Gold) : new Color(0.35f, 0.33f, 0.42f), 12, false, 1);
        }

        UiKit.DrawText(this, $"生命上限  {Mathf.RoundToInt(stats.MaxHp)}", 176, 226, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"法力上限  {Mathf.RoundToInt(stats.MaxMp)}", 176, 242, UiKit.TextCol, 12);
        UiKit.DrawText(this, "点击 [+] 分配属性点", 176, 270, UiKit.Muted, 12);
        UiKit.DrawText(this, "每级获得 5 点", 176, 284, UiKit.Muted, 12);

        // ---- right column ----
        float x = 324, y0 = 76;
        UiKit.DrawText(this, $"伤害  {stats.WeaponMin:0}-{stats.WeaponMax:0}", x, y0, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"攻速  {stats.WeaponAps * (1f + stats.AttackSpeed / 100f):0.00}", x, y0 + 14, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"暴击  {stats.CritChance:0.0}%  暴伤 {stats.CritDamage:0}%", x, y0 + 28, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"护甲  {Mathf.RoundToInt(stats.Armor)}", x, y0 + 42, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"火抗 {stats.ResFire:0}%  冰抗 {stats.ResCold:0}%", x, y0 + 56, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"电抗 {stats.ResLightning:0}%  毒抗 {stats.ResPoison:0}%", x, y0 + 70, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"移速 {stats.MoveSpeed:0}%  寻宝 {stats.MagicFind:0}%", x, y0 + 84, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"生命偷取 {stats.LifeLeech:0.#}%  法力偷取 {stats.ManaLeech:0.#}%", x, y0 + 98, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"生命回复 {stats.HpRegen:0.0}/秒", x, y0 + 112, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"法力回复 {stats.MpRegen:0.0}/秒", x, y0 + 126, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"法术强度 {stats.SpellPower:0}  伤害加成 {stats.DamagePct:0}%", x, y0 + 140, UiKit.TextCol, 12);
        string weaponLabel = stats.WeaponName;
        if (!string.IsNullOrEmpty(stats.WeaponType))
            weaponLabel += $"（{ItemGenerator.WeaponTypeName(stats.WeaponType)}）";
        UiKit.DrawText(this, $"武器  {weaponLabel}", x, y0 + 160, UiKit.Muted, 12);
        UiKit.DrawText(this, $"击杀 {data.Kills}  深度 {data.Depth}", x, y0 + 174, UiKit.Muted, 12);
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
            for (int i = 0; i < 4; i++)
            {
                if (!_plusRects[i].HasPoint(mb.Position)) continue;
                if (data.StatPoints <= 0)
                {
                    AudioManager.I?.PlaySfx("error", -10f);
                    break;
                }
                data.StatPoints--;
                switch (i)
                {
                    case 0: data.Strength++; break;
                    case 1: data.Dexterity++; break;
                    case 2: data.Vitality++; break;
                    case 3: data.Energy++; break;
                }
                AudioManager.I?.PlaySfx("ui_click", -6f);
                if (Level != null && IsInstanceValid(Level) && Level.Player != null && IsInstanceValid(Level.Player))
                    Level.Player.RecalcStats(false);
                break;
            }
            AcceptEvent();
        }
    }
}
