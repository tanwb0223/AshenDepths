using Godot;

namespace AshenDepths;

/// <summary>Character sheet: attributes, stat point allocation and derived stats.</summary>
public partial class CharacterPanel : Control
{
    public Level Level;

    private readonly Rect2 _win = new(90, 22, 460, 318);
    private readonly Rect2[] _plusRects = new Rect2[4];
    private static readonly Rect2 ResetRect = new(106, 298, 208, 20);
    private static readonly Rect2 PrestigeRect = new(330, 298, 204, 20);
    private static readonly Rect2 AppearanceRect = new(300, 272, 234, 18);
    private int _hoverPlus = -1;
    private bool _hoverReset;
    private bool _hoverPrestige, _hoverAppearance;
    private bool _prestigeArmed;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 4; i++) _plusRects[i] = new Rect2(184, 136 + i * 20 - 1, 18, 16);
    }

    public void Bind(Level level) { Level = level; }

    /// <summary>Dev/test hook: whether the prestige confirmation is armed.</summary>
    public bool PrestigeArmed => _prestigeArmed;
    /// <summary>Dev/test hook: presses the prestige button the same way a click does.</summary>
    public void DebugPressPrestige()
    {
        if (!Visible) return;
        var data = Game.I.Data;
        if (!data.CanPrestige) return;
        if (!_prestigeArmed) { _prestigeArmed = true; return; }
        _prestigeArmed = false;
        Game.I.PrestigeReset();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            // disarm the prestige confirmation when the panel is closed so reopening it
            // cannot turn a single click into a destructive prestige reset
            if (_prestigeArmed) _prestigeArmed = false;
            return;
        }
        Vector2 m = GetLocalMousePosition();
        int hp = -1;
        for (int i = 0; i < 4; i++)
            if (_plusRects[i].HasPoint(m)) hp = i;
        _hoverPlus = hp;
        _hoverReset = ResetRect.HasPoint(m);
        _hoverPrestige = PrestigeRect.HasPoint(m);
        _hoverAppearance = AppearanceRect.HasPoint(m);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        var stats = data.ComputeStats();
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.42f));
        PanelKit.DrawWindow(this, _win, "角色");

        // ---- left column ----
        UiKit.DrawText(this, $"等级 {data.Level}", 106, 76, UiKit.Gold, 12);
        UiKit.DrawText(this, $"经验 {data.Xp}/{SaveData.XpToNext(data.Level)}", 106, 90, UiKit.Muted, 12);
        int need = SaveData.XpToNext(data.Level);
        DrawRect(new Rect2(105, 106, 132, 6), new Color("#0a0810"));
        DrawRect(new Rect2(106, 107, 130, 4), new Color("#1c1830"));
        DrawRect(new Rect2(106, 107, 130 * Mathf.Clamp(data.Xp / (float)need, 0f, 1f), 4), new Color("#7c6ad8"));

        UiKit.DrawText(this, $"属性点：{data.StatPoints}", 106, 118, data.StatPoints > 0 ? UiKit.Green : UiKit.Muted, 12);

        string[] names = { "力量", "敏捷", "体能", "精力" };
        float[] baseVals = { data.Strength, data.Dexterity, data.Vitality, data.Energy };
        float[] totalVals = { stats.Strength, stats.Dexterity, stats.Vitality, stats.Energy };
        for (int i = 0; i < 4; i++)
        {
            float y = 136 + i * 20;
            UiKit.DrawText(this, names[i], 106, y, UiKit.TextCol, 12);
            UiKit.DrawText(this, ((int)totalVals[i]).ToString(), 158, y, Colors.White, 12, false, 2);
            float bonus = totalVals[i] - baseVals[i];
            if (bonus > 0.5f) UiKit.DrawText(this, $"+{(int)bonus}", 164, y, UiKit.Green, 12);
            var pr = _plusRects[i];
            PanelKit.DrawSlot(this, pr, _hoverPlus == i && data.StatPoints > 0);
            UiKit.DrawText(this, "+", pr.Position.X + 9, pr.Position.Y + 1, data.StatPoints > 0 ? (_hoverPlus == i ? Colors.White : UiKit.Gold) : new Color(0.35f, 0.33f, 0.42f), 12, false, 1);
        }

        UiKit.DrawText(this, $"生命上限  {Mathf.RoundToInt(stats.MaxHp)}", 106, 226, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"法力上限  {Mathf.RoundToInt(stats.MaxMp)}", 106, 242, UiKit.TextCol, 12);
        UiKit.DrawText(this, "点击 [+] 分配属性点", 106, 270, UiKit.Muted, 12);
        int respecCost = SaveData.RespecCost(data.Level);
        bool canReset = data.AllocatedStatPoints() > 0;
        bool afford = data.Gold >= respecCost;
        PanelKit.DrawSlot(this, ResetRect, _hoverReset && canReset);
        UiKit.DrawText(this, $"重置属性点（{respecCost} 金）", ResetRect.Position.X + ResetRect.Size.X / 2f, ResetRect.Position.Y + 4,
            canReset ? (afford ? (_hoverReset ? Colors.White : UiKit.Gold) : UiKit.Red) : UiKit.Muted, 12, false, 1);
        bool canPrestige = data.CanPrestige;
        PanelKit.DrawSlot(this, PrestigeRect, _hoverPrestige && canPrestige);
        string prestigeTxt = data.Prestige > 0
            ? (_prestigeArmed ? "再次点击确认转生！" : $"转生（{data.Prestige} 次 · 巅峰 {data.ParagonPoints}）")
            : (_prestigeArmed ? "再次点击确认转生！" : "转生（需通关或 20 层且等级20）");
        Color pc = canPrestige ? (_prestigeArmed ? UiKit.Red : (_hoverPrestige ? Colors.White : new Color("#c58cff"))) : UiKit.Muted;
        UiKit.DrawText(this, Hud.FitText(prestigeTxt, 12, PrestigeRect.Size.X - 6), PrestigeRect.Position.X + PrestigeRect.Size.X / 2f, PrestigeRect.Position.Y + 4, pc, 12, false, 1);

        if (data.ParagonPoints > 0)
            UiKit.DrawText(this, $"巅峰 {data.ParagonPoints} 点：伤害 +{data.ParagonPoints * 2}% · 生命 +{data.ParagonPoints * 2}% · 寻宝 +{data.ParagonPoints * 2}%", 300, 226, new Color("#c58cff"), 12);
        // appearance (幻化) cycle button
        HeroSprite.RefreshAppearances(data);
        int appIdx = System.Array.FindIndex(HeroSprite.Appearances, a => a.id == (data.Appearance ?? ""));
        if (appIdx < 0) appIdx = 0;
        var appCur = HeroSprite.Appearances[appIdx];
        var appNext = HeroSprite.Appearances[(appIdx + 1) % HeroSprite.Appearances.Length];
        PanelKit.DrawSlot(this, AppearanceRect, _hoverAppearance);
        string appTxt = $"外观：{appCur.name}";
        if (appNext.id != "" && !data.UnlockedAppearances.Contains(appNext.id)) appTxt += "  ▸ 未解锁";
        UiKit.DrawText(this, appTxt, AppearanceRect.Position.X + AppearanceRect.Size.X / 2f, AppearanceRect.Position.Y + 3,
            _hoverAppearance ? Colors.White : new Color("#c8a860"), 12, false, 1);
        // appearance swatch
        var (swC, _, _, _) = HeroSprite.AppearanceColors(appCur.id);
        DrawRect(new Rect2(AppearanceRect.Position.X + 6, AppearanceRect.Position.Y + 5, 8, 8), swC);
        DrawRect(new Rect2(AppearanceRect.Position.X + 6, AppearanceRect.Position.Y + 5, 8, 1), swC.Lightened(0.4f));
        // ---- held relics (run-scoped) along the bottom ----
        string relicLine = Relics.HeldCount(data) == 0
            ? "遗物 0/6：暂无（击败首领 / 试炼神龛可选）"
            : "遗物 " + Relics.HeldCount(data) + "/6：" + string.Join(" · ", data.Relics.ConvertAll(rid => DataRegistry.Relic(rid)?.Name ?? rid));
        UiKit.DrawText(this, Hud.FitText(relicLine, 10, 428), 106, 320, Relics.HeldCount(data) == 0 ? UiKit.Muted : new Color(0.85f, 0.8f, 0.95f), 10);

        // ---- right column ----
        float x = 300, y0 = 72, dy = 13;
        UiKit.DrawText(this, $"伤害  {stats.WeaponMin:0}-{stats.WeaponMax:0}", x, y0, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"攻速  {stats.WeaponAps * (1f + stats.AttackSpeed / 100f):0.00}", x, y0 + dy, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"暴击  {stats.CritChance:0.0}%  暴伤 {stats.CritDamage:0}%  致命 {stats.DeadlyStrike:0}%", x, y0 + dy * 2, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"防御  {Mathf.RoundToInt(stats.Armor)}  准确 {stats.AttackRating:0}", x, y0 + dy * 3, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"格挡 {stats.BlockChance:0}%  物抗 {stats.PhysicalRes:0}%  魔抗 {stats.ResMagic:0}%", x, y0 + dy * 4, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"火抗 {stats.ResFire:0}%  冰抗 {stats.ResCold:0}%", x, y0 + dy * 5, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"电抗 {stats.ResLightning:0}%  毒抗 {stats.ResPoison:0}%", x, y0 + dy * 6, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"穿透 {stats.Penetration:0}%  压碎 {stats.CrushingBlow:0}%", x, y0 + dy * 7, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"移速 {stats.MoveSpeed:0}%  寻宝 {stats.MagicFind:0}%", x, y0 + dy * 8, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"生命偷取 {stats.LifeLeech:0.#}%  法力偷取 {stats.ManaLeech:0.#}%", x, y0 + dy * 9, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"生命回复 {stats.HpRegen:0.0}/秒  法力回复 {stats.MpRegen:0.0}/秒", x, y0 + dy * 10, UiKit.TextCol, 12);
        UiKit.DrawText(this, $"法术强度 {stats.SpellPower:0}  伤害加成 {stats.DamagePct:0}%  独立增伤 {stats.DamageMore:0}%", x, y0 + dy * 11, UiKit.TextCol, 12);
        string weaponLabel = stats.WeaponName;
        if (!string.IsNullOrEmpty(stats.WeaponType))
            weaponLabel += $"（{ItemGenerator.WeaponTypeName(stats.WeaponType)}）";
        UiKit.DrawText(this, $"武器  {weaponLabel}", x, y0 + dy * 13, UiKit.Muted, 12);
        UiKit.DrawText(this, $"击杀 {data.Kills}  深度 {data.Depth}", x, y0 + dy * 14, UiKit.Muted, 12);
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
            if (AppearanceRect.HasPoint(mb.Position))
            {
                HeroSprite.RefreshAppearances(data);
                int ai = System.Array.FindIndex(HeroSprite.Appearances, a => a.id == (data.Appearance ?? ""));
                if (ai < 0) ai = 0;
                int tries = 0;
                do
                {
                    ai = (ai + 1) % HeroSprite.Appearances.Length;
                    tries++;
                } while (tries < HeroSprite.Appearances.Length && HeroSprite.Appearances[ai].id != "" && !data.UnlockedAppearances.Contains(HeroSprite.Appearances[ai].id));
                var chosen = HeroSprite.Appearances[ai];
                if (chosen.id != "" && !data.UnlockedAppearances.Contains(chosen.id))
                {
                    Game.I.Notify($"{chosen.name} 尚未解锁：{HeroSprite.AppearanceUnlockHint(chosen.id)}", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                }
                else
                {
                    data.Appearance = chosen.id;
                    if (Level != null && IsInstanceValid(Level) && Level.Player != null && IsInstanceValid(Level.Player))
                        Level.Player.RecalcStats(false);
                    AudioManager.I?.PlaySfx("equip", -6f);
                    Game.I.Notify($"已切换外观：{chosen.name}（{chosen.desc}）", UiKit.Gold);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (PrestigeRect.HasPoint(mb.Position))
            {
                if (!data.CanPrestige)
                {
                    Game.I.Notify("尚未满足转生条件（通关或到达 20 层且等级 ≥ 20）", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                }
                else if (!_prestigeArmed)
                {
                    _prestigeArmed = true;
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                }
                else
                {
                    _prestigeArmed = false;
                    Game.I.PrestigeReset();
                    AudioManager.I?.PlaySfx("levelup", -3f);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (ResetRect.HasPoint(mb.Position))
            {
                int refund = data.AllocatedStatPoints();
                if (refund <= 0)
                {
                    Game.I.Notify("没有可重置的属性点。", UiKit.Muted);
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
                        int back = data.ResetAttributes();
                        AudioManager.I?.PlaySfx("equip", -5f);
                        Game.I.Notify($"已重置属性点，返还 {back} 点（消耗 {cost} 金币）。", UiKit.Gold);
                        if (Level != null && IsInstanceValid(Level) && Level.Player != null && IsInstanceValid(Level.Player))
                            Level.Player.RecalcStats(false);
                    }
                }
                AcceptEvent();
                return;
            }
            AcceptEvent();
        }
    }
}
