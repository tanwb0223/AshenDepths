using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Skill-tree window (D2 style): three tabs per class, 10 node rows with prerequisites,
/// synergies, passive/aura/summon labels, max rank 20 and a detail panel.
/// </summary>
public partial class SkillPanel : Control
{
    public Level Level;

    private static readonly Rect2 Win = new(16, 6, 608, 348);
    private const int RowH = 25;
    private const int VisibleRows = 10;
    private static readonly Vector2 ListPos = new(26, 76);
    private const int ListW = 370;
    private static readonly Rect2 DetailRect = new(402, 76, 210, 250);

    private Rect2[] _tabRects = new Rect2[3];
    private Rect2[] _rowRects = new Rect2[VisibleRows];
    private Rect2[] _plusRects = new Rect2[VisibleRows];
    private int _treeIndex;
    private int _hoverTab = -1, _hoverRow = -1, _hoverPlus = -1, _detailRow;
    private bool _hoverReset;
    private bool _hoverHotkey;
    private float _t;
    private static Rect2 ResetRect => new(Win.Position.X + 10, Win.End.Y - 26, 196, 20);
    private static Rect2 HotkeyRect => new(Win.Position.X + 214, Win.End.Y - 26, 96, 20);

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 3; i++)
        {
            float x = Win.Position.X + 10 + i * 198;
            _tabRects[i] = new Rect2(x, 48, 192, 22);
        }
        for (int i = 0; i < VisibleRows; i++)
        {
            float y = ListPos.Y + i * RowH;
            _rowRects[i] = new Rect2(ListPos.X, y, ListW, RowH - 1);
            _plusRects[i] = new Rect2(ListPos.X + ListW - 24, y + 3, 20, 18);
        }
    }

    public void Bind(Level level) { Level = level; }

    private ClassDef Cls => DataRegistry.ClassFor(Game.I?.Data?.ClassId);
    private List<SkillDef> CurrentTreeSkills()
    {
        var cls = Cls;
        if (cls == null || cls.Trees == null || cls.Trees.Count == 0) return new List<SkillDef>();
        int ti = Mathf.Clamp(_treeIndex, 0, cls.Trees.Count - 1);
        return DataRegistry.TreeSkills(cls.Id, cls.Trees[ti].Id);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int ht = -1, hr = -1, hp = -1;
        for (int i = 0; i < 3; i++) if (_tabRects[i].HasPoint(m)) ht = i;
        for (int i = 0; i < VisibleRows; i++)
        {
            if (_rowRects[i].HasPoint(m)) hr = i;
            if (_plusRects[i].HasPoint(m)) hp = i;
        }
        _hoverTab = ht;
        _hoverRow = hr;
        _hoverPlus = hp;
        if (hr >= 0) _detailRow = hr;
        _hoverReset = ResetRect.HasPoint(m);
        _hoverHotkey = HotkeyRect.HasPoint(m);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        var cls = Cls;
        if (cls == null) return;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.45f));
        PanelKit.DrawWindow(this, Win, $"技能树 · {cls.Name}");

        // ---- header ----
        UiKit.DrawText(this, $"技能点：{data.SkillPoints}", Win.Position.X + 14, 32, data.SkillPoints > 0 ? UiKit.Green : UiKit.Muted, 12);
        UiKit.DrawText(this, $"{cls.Archetype} · 主属性 {cls.PrimaryStat}", Win.End.X - 12, 32, UiKit.Muted, 12, false, 2);

        // ---- tree tabs ----
        for (int i = 0; i < cls.Trees.Count && i < _tabRects.Length; i++)
        {
            var tree = cls.Trees[i];
            var r = _tabRects[i];
            bool sel = i == _treeIndex;
            bool hov = _hoverTab == i;
            Color tc = Color.FromHtml(string.IsNullOrEmpty(tree.Color) ? "#c8a860" : tree.Color);
            DrawRect(r, sel ? new Color(tc.R * 0.28f, tc.G * 0.28f, tc.B * 0.28f, 0.95f) : (hov ? new Color(0.13f, 0.12f, 0.2f, 0.92f) : new Color(0.07f, 0.06f, 0.12f, 0.85f)));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 2), new Color(tc.R, tc.G, tc.B, sel ? 0.95f : 0.45f));
            DrawRect(new Rect2(r.Position.X, r.End.Y - 1, r.Size.X, 1), new Color(0.08f, 0.07f, 0.12f, 0.9f));
            UiKit.DrawText(this, tree.Name, r.Position.X + r.Size.X / 2f, r.Position.Y + 5, sel ? Colors.White : (hov ? UiKit.TextCol : UiKit.Muted), 12, false, 1);
        }

        // ---- skill rows ----
        var treeSkills = CurrentTreeSkills();
        for (int i = 0; i < VisibleRows && i < treeSkills.Count; i++)
        {
            var def = treeSkills[i];
            int lvl = data.SkillLevel(def.Id);
            bool known = lvl > 0;
            bool hov = _hoverRow == i;
            var r = _rowRects[i];
            bool canInvest = DataRegistry.CanInvest(data, def, out _);
            Color rowBg = hov ? new Color(0.12f, 0.1f, 0.19f, 0.85f) : new Color(0.07f, 0.065f, 0.12f, 0.62f);
            if (i == _detailRow) rowBg = new Color(0.11f, 0.095f, 0.17f, 0.8f);
            DrawRect(r, rowBg);
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), new Color(0.21f, 0.19f, 0.31f, 0.8f));

            var slot = new Rect2(r.Position.X + 2, r.Position.Y + 1, 22, 22);
            PanelKit.DrawSlot(this, slot, false);
            var icon = SkillIcons.GetSmall(def);
            DrawTextureRect(icon, new Rect2(slot.Position.X + 1, slot.Position.Y + 1, 20, 20), false, known ? Colors.White : new Color(0.38f, 0.36f, 0.46f));

            Color nameCol = known ? UiKit.Gold : (canInvest ? UiKit.TextCol : UiKit.Muted);
            UiKit.DrawText(this, def.Name, r.Position.X + 28, r.Position.Y + 3, nameCol, 12);
            string typeInfo = def.Kind switch
            {
                "passive" => "被动",
                "aura" => "光环",
                "summon" => $"[{GameSettings.SkillKey(def)}] 召唤",
                _ => $"[{GameSettings.SkillKey(def)}] {def.MpCost:0.#}法 {def.Cooldown:0.#}s",
            };
            UiKit.DrawText(this, typeInfo, r.Position.X + 116, r.Position.Y + 3, known ? UiKit.Muted : new Color(0.48f, 0.45f, 0.56f), 12);
            string rightText = known ? $"Lv{lvl}/{def.MaxRank}" : (data.Level < def.ReqLevel ? $"需{def.ReqLevel}级" : "未学");
            Color rc = known ? UiKit.TextCol : (data.Level < def.ReqLevel ? UiKit.Red : UiKit.Muted);
            UiKit.DrawText(this, rightText, r.Position.X + ListW - 28, r.Position.Y + 3, rc, 12, false, 2);

            var pr = _plusRects[i];
            bool canPlus = canInvest && data.SkillPoints > 0;
            PanelKit.DrawSlot(this, pr, _hoverPlus == i && canPlus);
            string plusTxt = lvl >= def.MaxRank ? "满" : "+";
            Color plusCol = canPlus ? (_hoverPlus == i ? Colors.White : UiKit.Gold) : new Color(0.35f, 0.33f, 0.42f);
            UiKit.DrawText(this, plusTxt, pr.Position.X + 10, pr.Position.Y + 1, plusCol, 12, false, 1);
        }

        // ---- detail panel ----
        DrawDetail(data, treeSkills);

        // ---- footer ----
        int respecCost = SaveData.RespecCost(data.Level);
        bool canReset = data.RefundableSkillPoints() > 0;
        bool afford = data.Gold >= respecCost;
        var rr = ResetRect;
        PanelKit.DrawSlot(this, rr, _hoverReset && canReset);
        UiKit.DrawText(this, $"重置技能点（{respecCost} 金）", rr.Position.X + rr.Size.X / 2f, rr.Position.Y + 4,
            canReset ? (afford ? (_hoverReset ? Colors.White : UiKit.Gold) : UiKit.Red) : UiKit.Muted, 12, false, 1);
        var hr = HotkeyRect;
        PanelKit.DrawSlot(this, hr, _hoverHotkey);
        UiKit.DrawText(this, "快捷键设置", hr.Position.X + hr.Size.X / 2f, hr.Position.Y + 4, _hoverHotkey ? Colors.White : UiKit.Gold, 12, false, 1);
        UiKit.DrawText(this, "左键 + 学习/升级 · 每级 1 点 · 上限 20 级", Win.End.X - 12, Win.End.Y - 24, UiKit.Muted, 12, false, 2);
    }

    private void DrawDetail(SaveData data, List<SkillDef> treeSkills)
    {
        DrawRect(DetailRect, new Color(0.05f, 0.045f, 0.09f, 0.85f));
        DrawRect(new Rect2(DetailRect.Position.X, DetailRect.Position.Y, DetailRect.Size.X, 1), new Color(0.28f, 0.24f, 0.4f, 0.85f));
        if (treeSkills.Count == 0) return;
        int di = Mathf.Clamp(_detailRow, 0, treeSkills.Count - 1);
        var def = treeSkills[di];
        int lvl = data.SkillLevel(def.Id);
        float x = DetailRect.Position.X + 8;
        float y = DetailRect.Position.Y + 6;

        var bigIcon = SkillIcons.Get(def);
        DrawTextureRect(bigIcon, new Rect2(x, y, 24, 24), false);
        UiKit.DrawText(this, def.Name, x + 30, y, UiKit.Gold, 12);
        string kindLabel = def.Kind switch
        {
            "passive" => "被动",
            "aura" => "光环",
            "summon" => "召唤",
            _ => "主动",
        };
        UiKit.DrawText(this, kindLabel, DetailRect.End.X - 8, y, UiKit.Muted, 12, false, 2);
        UiKit.DrawText(this, $"等级 {lvl}/{def.MaxRank} 需Lv{def.ReqLevel}", x + 30, y + 14, UiKit.TextCol, 12);
        y += 30;

        var lines = (def.Desc ?? "").Split('\n');
        for (int k = 0; k < lines.Length && k < 3; k++)
        {
            UiKit.DrawText(this, lines[k], x, y, new Color(0.78f, 0.76f, 0.85f), 12);
            y += 12;
        }
        y += 4;

        // prerequisites
        if (def.Prereq != null && def.Prereq.Length > 0)
        {
            foreach (var p in def.Prereq)
            {
                if (string.IsNullOrEmpty(p)) continue;
                string pname = DataRegistry.SkillMap.TryGetValue(p, out var pd) ? pd.Name : p;
                bool ok = data.SkillLevel(p) > 0;
                UiKit.DrawText(this, $"前置：{pname} {(ok ? "✓" : "×")}", x, y, ok ? UiKit.Green : UiKit.Red, 12);
                y += 12;
            }
        }
        else
        {
            UiKit.DrawText(this, "前置：无", x, y, UiKit.Muted, 12);
            y += 12;
        }

        // synergies
        if (def.Synergies != null && def.Synergies.Count > 0)
        {
            foreach (var sw in def.Synergies)
            {
                if (sw == null) continue;
                string sname = DataRegistry.SkillMap.TryGetValue(sw.Skill, out var sd) ? sd.Name : sw.Skill;
                int srank = data.SkillLevel(sw.Skill);
                float amt = srank * sw.PerRank;
                string txt = $"协同:{sname} {sw.PerRank:0.#}%/级(现+{amt:0.#}%)";
                Color c = srank > 0 ? UiKit.Green : UiKit.Muted;
                // keep inside the 210px detail panel; shrink to one line
                if (UiKit.TextSize(txt, 12).X > DetailRect.Size.X - 14) txt = $"协同:{sname} {sw.PerRank:0.#}%(+{amt:0.#}%)";
                UiKit.DrawText(this, txt, x, y, c, 12);
                y += 12;
            }
            float total = DataRegistry.SynergyPercent(def, data);
            if (total > 0f)
            {
                UiKit.DrawText(this, $"当前协同加成：+{total:0.#}%", x, y, new Color("#a0d080"), 12);
                y += 12;
            }
        }
        else
        {
            UiKit.DrawText(this, "协同：无", x, y, UiKit.Muted, 12);
            y += 12;
        }

        // state / reason
        y += 4;
        if (lvl >= def.MaxRank)
            UiKit.DrawText(this, "已达等级上限", x, y, UiKit.Muted, 12);
        else if (data.SkillPoints <= 0)
            UiKit.DrawText(this, "技能点不足", x, y, UiKit.Red, 12);
        else if (DataRegistry.CanInvest(data, def, out string reason))
            UiKit.DrawText(this, "可学习 / 升级（消耗 1 点）", x, y, UiKit.Green, 12);
        else
            UiKit.DrawText(this, reason ?? "无法学习", x, y, UiKit.Red, 12);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            var data = Game.I.Data;
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position))
            {
                Game.I.Ui.CloseAllPanels();
                AcceptEvent();
                return;
            }
            var cls = Cls;
            for (int i = 0; i < 3 && cls != null && i < cls.Trees.Count; i++)
            {
                if (_tabRects[i].HasPoint(mb.Position))
                {
                    if (_treeIndex != i)
                    {
                        _treeIndex = i;
                        _detailRow = 0;
                        _hoverRow = -1;
                        _hoverPlus = -1;
                        AudioManager.I?.PlaySfx("ui_click", -8f);
                    }
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
            }
            var treeSkills = CurrentTreeSkills();
            for (int i = 0; i < VisibleRows && i < treeSkills.Count; i++)
            {
                // plus button sits inside the row rect, so it must be tested first
                if (!_plusRects[i].HasPoint(mb.Position))
                {
                    if (_rowRects[i].HasPoint(mb.Position))
                    {
                        _detailRow = i;
                        QueueRedraw();
                        AcceptEvent();
                        return;
                    }
                    continue;
                }
                var def = treeSkills[i];
                if (DataRegistry.InvestSkill(data, def, out string reason))
                {
                    AudioManager.I?.PlaySfx("equip", -5f);
                    Game.I.Notify($"{def.Name} 提升至 {data.SkillLevel(def.Id)} 级。", UiKit.Gold);
                    Codex.OnSkillLearned(def.Id);
                    Story.OnSkillChanged();
                    if (Level != null && IsInstanceValid(Level) && Level.Player != null && IsInstanceValid(Level.Player))
                        Level.Player.RecalcStats(false);
                }
                else
                {
                    Game.I.Notify(reason ?? "无法学习", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -10f);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (HotkeyRect.HasPoint(mb.Position))
            {
                Game.I.Ui.OpenHotkeys();
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (ResetRect.HasPoint(mb.Position))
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
                        Game.I.Notify($"已重置技能点，返还 {back} 点（保留初始技能 1 级，消耗 {cost} 金币）。", UiKit.Gold);
                        if (Level != null && IsInstanceValid(Level) && Level.Player != null && IsInstanceValid(Level.Player))
                            Level.Player.RecalcStats(false);
                    }
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            AcceptEvent();
        }
    }
}
