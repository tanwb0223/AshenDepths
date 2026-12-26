using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Codex (图鉴) + drop encyclopedia: tabs for Monsters / Bases / Uniques / Skills / Gems / Drops.
/// Locked entries show only a hint; unlocked entries show full details. Drop tab reuses the real
/// drop rules and shows player drop statistics.
/// </summary>
public partial class CodexPanel : Control
{
    private static readonly Rect2 Win = new(20, 6, 600, 348);
    private const int RowH = 17, VisibleRows = 14;
    private static readonly Rect2 ListRect = new(30, 72, 196, 270);
    private static readonly Rect2 DetailRect = new(234, 72, 376, 270);
    private static readonly string[] Tabs = { "monster", "base", "unique", "skill", "gem", "runeword", "relic", "drop" };
    private static readonly string[] TabNames = { "怪物", "装备底材", "独特/套装", "技能", "宝石符文", "符文之语", "遗物", "掉落百科" };
    private static readonly Rect2[] TabRects = BuildTabs();

    private int _tab;
    private int _selected;
    private int _scroll;
    private int _hoverRow = -1, _hoverTab = -1;
    private List<string> _ids = new();

    private static Rect2[] BuildTabs()
    {
        var arr = new Rect2[8];
        for (int i = 0; i < 8; i++) arr[i] = new Rect2(30 + i * 73, 44, 71, 20);
        return arr;
    }

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    public void Open(string tabId = null)
    {
        if (!string.IsNullOrEmpty(tabId))
        {
            for (int i = 0; i < Tabs.Length; i++)
                if (Tabs[i] == tabId) { _tab = i; break; }
        }
        _selected = 0;
        _scroll = 0;
        RebuildIds();
        Visible = true;
        AudioManager.I?.PlaySfx("select", -10f, 0.03f);
        QueueRedraw();
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
    }

    public string CurrentTab => Tabs[Mathf.Clamp(_tab, 0, Tabs.Length - 1)];

    private void RebuildIds()
    {
        _ids.Clear();
        switch (Tabs[_tab])
        {
            case "monster":
                foreach (var m in DataRegistry.Monsters.Values) if (m != null) _ids.Add(m.Id);
                _ids.Sort((a, b) => DataRegistry.Monsters[a].MinDepth != DataRegistry.Monsters[b].MinDepth
                    ? DataRegistry.Monsters[a].MinDepth.CompareTo(DataRegistry.Monsters[b].MinDepth) : string.CompareOrdinal(a, b));
                break;
            case "base":
                foreach (var b in DataRegistry.BaseList) if (b != null) _ids.Add(b.Id);
                break;
            case "unique":
                foreach (var u in DataRegistry.Uniques) if (u != null) _ids.Add(u.Id);
                break;
            case "skill":
                foreach (var s in DataRegistry.Skills) if (s != null) _ids.Add(s.Id);
                break;
            case "gem":
                foreach (var g in DataRegistry.GemList) if (g != null) _ids.Add(g.Id);
                break;
            case "runeword":
                foreach (var rw in DataRegistry.Runewords) if (rw != null) _ids.Add(rw.Id);
                break;
            case "relic":
                foreach (var rl in DataRegistry.Relics) if (rl != null) _ids.Add(rl.Id);
                break;
            case "drop":
                for (int i = 0; i < DropStats.Sources.Length; i++) _ids.Add(DropStats.Sources[i].id);
                break;
        }
        if (_selected >= _ids.Count) _selected = Mathf.Max(0, _ids.Count - 1);
        if (_scroll > Mathf.Max(0, _ids.Count - VisibleRows)) _scroll = Mathf.Max(0, _ids.Count - VisibleRows);
    }

    private string EntryName(string id)
    {
        switch (Tabs[_tab])
        {
            case "monster": return DataRegistry.Monsters.TryGetValue(id, out var m) ? m.Name : id;
            case "base": return DataRegistry.Bases.TryGetValue(id, out var b) ? b.Name : id;
            case "unique": return DataRegistry.UniqueMap.TryGetValue(id, out var u) ? u.Name : id;
            case "skill": return DataRegistry.SkillMap.TryGetValue(id, out var s) ? s.Name : id;
            case "gem": return DataRegistry.Gem(id)?.Name ?? id;
            case "runeword": return DataRegistry.Runeword(id)?.Name ?? id;
            case "relic": return DataRegistry.Relic(id)?.Name ?? id;
            case "drop": return id switch { "monster" => "普通怪物", "elite" => "精英怪", "boss" => "守层 Boss", "chest" => "宝箱", "altar" => "供奉祭坛", "shop" => "皮普货摊", _ => id };
        }
        return id;
    }

    private bool IsUnlocked(string id)
    {
        switch (Tabs[_tab])
        {
            case "monster": return Codex.IsMonsterSeen(id);
            case "base": return Codex.IsBaseSeen(id);
            case "unique": return Codex.IsUniqueSeen(id);
            case "skill": return Codex.IsSkillSeen(id);
            case "gem": return Codex.IsGemSeen(id);
            case "runeword": return Codex.IsRunewordSeen(id);
            case "relic": return Codex.IsRelicSeen(id);
            default: return true;
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        RebuildIds();
        Vector2 m = GetLocalMousePosition();
        int hov = -1, ht = -1;
        for (int i = 0; i < Tabs.Length; i++) if (TabRects[i].HasPoint(m)) ht = i;
        for (int i = 0; i < VisibleRows && _scroll + i < _ids.Count; i++)
        {
            var r = new Rect2(ListRect.Position.X, ListRect.Position.Y + i * RowH, ListRect.Size.X, RowH - 1);
            if (r.HasPoint(m)) hov = _scroll + i;
        }
        _hoverTab = ht;
        _hoverRow = hov;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        RebuildIds();
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.5f));
        PanelKit.DrawWindow(this, Win, "图鉴 · 掉落百科");

        // progress header (right aligned)
        string header = Tabs[_tab] switch
        {
            "monster" => $"怪物 {Codex.MonsterProgress().seen}/{Codex.MonsterProgress().total}",
            "base" => $"底材 {Codex.BaseProgress().seen}/{Codex.BaseProgress().total}",
            "unique" => $"独特 {Codex.UniqueProgress().seen}/{Codex.UniqueProgress().total}",
            "skill" => $"技能 {Codex.SkillProgress().seen}/{Codex.SkillProgress().total}",
            "gem" => $"宝石 {Codex.GemProgress().seen}/{Codex.GemProgress().total}",
            "runeword" => $"符文之语 {Codex.RunewordProgress().seen}/{Codex.RunewordProgress().total}",
            "relic" => $"遗物 {Codex.RelicProgress().seen}/{Codex.RelicProgress().total}",
            _ => $"当前难度 {Difficulty.Current.Name} · 第 {Game.I?.Data?.Depth ?? 1} 层",
        };
        UiKit.DrawText(this, header, Win.End.X - 40, 14, UiKit.Gold, 12, false, 2);

        // tabs
        for (int i = 0; i < Tabs.Length; i++)
        {
            var r = TabRects[i];
            bool sel = i == _tab;
            bool hov = _hoverTab == i;
            DrawRect(r, sel ? new Color(0.28f, 0.22f, 0.14f, 0.95f) : (hov ? new Color(0.14f, 0.12f, 0.22f, 0.9f) : new Color(0.07f, 0.06f, 0.12f, 0.85f)));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), sel ? UiKit.Gold : new Color(0.25f, 0.22f, 0.36f, 0.8f));
            UiKit.DrawText(this, TabNames[i], r.Position.X + r.Size.X / 2f, r.Position.Y + 4, sel ? Colors.White : (hov ? UiKit.TextCol : UiKit.Muted), 12, false, 1);
        }

        // list
        DrawRect(ListRect, new Color(0.05f, 0.045f, 0.09f, 0.75f));
        DrawRect(new Rect2(ListRect.Position.X, ListRect.Position.Y, ListRect.Size.X, 1), new Color(0.26f, 0.23f, 0.38f, 0.8f));
        for (int i = 0; i < VisibleRows && _scroll + i < _ids.Count; i++)
        {
            int idx = _scroll + i;
            string id = _ids[idx];
            bool unlocked = IsUnlocked(id);
            bool sel = idx == _selected;
            bool hov = idx == _hoverRow;
            float y = ListRect.Position.Y + 4 + i * RowH;
            var row = new Rect2(ListRect.Position.X + 2, y - 1, ListRect.Size.X - 4, RowH);
            if (sel) DrawRect(row, new Color(0.22f, 0.18f, 0.32f, 0.95f));
            else if (hov) DrawRect(row, new Color(0.12f, 0.1f, 0.19f, 0.8f));
            string nm = EntryName(id);
            if (!unlocked) nm = "？？？";
            if (UiKit.TextSize(nm, 12).X > ListRect.Size.X - 30) nm = nm.Substring(0, Mathf.Max(1, nm.Length - 2));
            UiKit.DrawText(this, unlocked ? "◆" : "◇", ListRect.Position.X + 6, y, unlocked ? UiKit.Gold : new Color(0.4f, 0.37f, 0.46f), 12);
            UiKit.DrawText(this, nm, ListRect.Position.X + 20, y, unlocked ? UiKit.TextCol : UiKit.Muted, 12);
            if (Tabs[_tab] == "drop")
            {
                int total = DropStats.TotalItemsObtained();
                UiKit.DrawText(this, "", ListRect.Position.X + ListRect.Size.X - 8, y, UiKit.Muted, 12, false, 2);
            }
        }
        if (_ids.Count > VisibleRows)
            UiKit.DrawText(this, $"{_scroll + 1}-{Mathf.Min(_ids.Count, _scroll + VisibleRows)}/{_ids.Count}", ListRect.End.X - 6, ListRect.End.Y - 13, UiKit.Muted, 10, false, 2);

        // detail
        DrawRect(DetailRect, new Color(0.05f, 0.045f, 0.09f, 0.75f));
        DrawRect(new Rect2(DetailRect.Position.X, DetailRect.Position.Y, DetailRect.Size.X, 1), new Color(0.26f, 0.23f, 0.38f, 0.8f));
        if (_selected >= 0 && _selected < _ids.Count)
            DrawDetail(_ids[_selected]);
        else
            UiKit.DrawText(this, "选择左侧条目查看详情", DetailRect.Position.X + 8, DetailRect.Position.Y + 8, UiKit.Muted, 12);

        UiKit.DrawText(this, "B / Esc 关闭 · 点击标签切换 · ↑↓ 选择", 320, Win.End.Y - 16, UiKit.Muted, 12, false, 1);
    }

    private void DrawDetail(string id)
    {
        var d = Game.I?.Data;
        float x = DetailRect.Position.X + 8;
        float y = DetailRect.Position.Y + 6;
        float w = DetailRect.Size.X - 16;
        switch (Tabs[_tab])
        {
            case "monster": DrawMonsterDetail(id, x, y, w); break;
            case "base": DrawBaseDetail(id, x, y, w); break;
            case "unique": DrawUniqueDetail(id, x, y, w); break;
            case "skill": DrawSkillDetail(id, x, y, w); break;
            case "gem": DrawGemDetail(id, x, y, w); break;
            case "runeword": DrawRunewordDetail(id, x, y, w); break;
            case "relic": DrawRelicDetail(id, x, y, w); break;
            case "drop": DrawDropDetail(id, x, y, w); break;
        }
    }

    private void DrawRelicDetail(string id, float x, float y, float w)
    {
        var rd = DataRegistry.Relic(id);
        if (rd == null) return;
        if (!Codex.IsRelicSeen(id)) { DrawLocked(Codex.RelicHint(), x, y, w); return; }
        Color accent = Color.FromHtml(string.IsNullOrEmpty(rd.Color) ? "#c8a860" : rd.Color);
        UiKit.DrawText(this, rd.Name, x, y, accent, 14); y += 18;
        UiKit.DrawText(this, "单局遗物 · 单次冒险最多持有 6 件", x, y, UiKit.Muted, 12); y += 15;
        var lines = UiKit.WrapText(rd.Desc ?? "", w, 12);
        foreach (var l in lines) { UiKit.DrawText(this, l, x, y, UiKit.TextCol, 12); y += 14; }
        y += 4;
        UiKit.DrawText(this, "获取途径：", x, y, UiKit.Gold, 12); y += 14;
        UiKit.DrawText(this, "· 试炼神龛清场（二选一）", x, y, UiKit.TextCol, 12); y += 13;
        UiKit.DrawText(this, "· 击败每层首领（二选一）", x, y, UiKit.TextCol, 12); y += 13;
        UiKit.DrawText(this, "· 试炼塔每波首领（二选一）", x, y, UiKit.TextCol, 12); y += 15;
        bool held = Relics.IsHeld(Game.I?.Data, id);
        UiKit.DrawText(this, held ? "当前冒险：已持有" : "当前冒险：未持有", x, y, held ? UiKit.Green : UiKit.Muted, 12);
    }

    private void DrawLocked(string hint, float x, float y, float w)
    {
        UiKit.DrawText(this, "？？？（未解锁）", x, y, UiKit.Muted, 14); y += 20;
        var lines = UiKit.WrapText(hint, w, 12);
        for (int i = 0; i < lines.Count && i < 3; i++) { UiKit.DrawText(this, lines[i], x, y, UiKit.TextCol, 12); y += 13; }
    }

    private void DrawMonsterDetail(string id, float x, float y, float w)
    {
        if (!DataRegistry.Monsters.TryGetValue(id, out var m)) return;
        if (!Codex.IsMonsterSeen(id)) { DrawLocked(Codex.MonsterHint(), x, y, w); return; }
        UiKit.DrawText(this, m.Name, x, y, UiKit.Gold, 14); y += 18;
        UiKit.DrawText(this, $"{(m.Boss ? "守层 Boss" : "普通/精英怪物")} · AI {AiName(m.Ai)}", x, y, UiKit.Muted, 12); y += 15;
        UiKit.DrawText(this, $"生命 {m.Hp:0}  伤害 {m.DmgMin:0}-{m.DmgMax:0}  防御 {m.Armor:0}", x, y, UiKit.TextCol, 12); y += 14;
        UiKit.DrawText(this, $"速度 {m.Speed:0}  攻击距离 {m.AttackRange:0}  冷却 {m.AttackCd:0.0}s", x, y, UiKit.TextCol, 12); y += 14;
        UiKit.DrawText(this, $"伤害类型 {Combat.TypeName(Combat.ParseType(m.DmgType))}  经验 {m.Xp}", x, y, UiKit.TextCol, 12); y += 14;
        UiKit.DrawText(this, $"出现深度：第 {Mathf.Max(1, m.MinDepth)} 层起", x, y, UiKit.TextCol, 12); y += 15;
        // resists
        UiKit.DrawText(this, "抗性：", x, y, UiKit.Gold, 12);
        string rs = "";
        foreach (var kv in m.Resist) rs += $"{ResistName(kv.Key)} {kv.Value:0}%  ";
        UiKit.DrawText(this, rs.Trim(), x + 38, y, UiKit.TextCol, 12); y += 15;
        // drop pool summary (linked to drop encyclopedia)
        UiKit.DrawText(this, "可能掉落：", x, y, UiKit.Gold, 12); y += 14;
        var lines = new List<string>
        {
            m.Boss ? "金币 + 药水×2 + 装备×3（含独特）+ 宝石/符文 2-3" : "金币（72%）+ 药水（10%/精英32%）+ 装备（16%/精英42%）+ 宝石/符文",
            "装备池：当前深度物品等级下的全部底材（随难度提升稀有/独特掉率）",
            "见「掉落百科」标签页查看各来源掉率与已获得统计",
        };
        foreach (var l in lines)
        {
            var wl = UiKit.WrapText(l, w, 12);
            for (int i = 0; i < wl.Count && i < 2; i++) { UiKit.DrawText(this, wl[i], x, y, UiKit.TextCol, 12); y += 13; }
            y += 1;
        }
    }

    private void DrawBaseDetail(string id, float x, float y, float w)
    {
        if (!DataRegistry.Bases.TryGetValue(id, out var b)) return;
        if (!Codex.IsBaseSeen(id)) { DrawLocked(Codex.BaseHint(), x, y, w); return; }
        UiKit.DrawText(this, b.Name, x, y, UiKit.Gold, 14); y += 18;
        UiKit.DrawText(this, $"槽位 {SlotName(b.Slot)} · 阶位 {b.Tier} · 需求等级 {b.ReqLevel} · 价值 {b.Value}", x, y, UiKit.Muted, 12); y += 15;
        if (b.IsWeapon)
        {
            UiKit.DrawText(this, $"伤害 {b.DmgMin}-{b.DmgMax}  攻速 {b.Aps:0.00}  类型 {ItemGenerator.WeaponTypeName(b.WeaponType)}", x, y, UiKit.TextCol, 12); y += 14;
            if (!string.IsNullOrEmpty(b.WeaponType) && !string.IsNullOrEmpty(ItemGenerator.WeaponTypeDesc(b.WeaponType)))
            {
                UiKit.DrawText(this, ItemGenerator.WeaponTypeDesc(b.WeaponType), x, y, new Color("#c8a860"), 12); y += 14;
            }
        }
        else if (b.Block > 0)
        {
            UiKit.DrawText(this, $"基础格挡 {b.Block}%", x, y, UiKit.TextCol, 12); y += 14;
        }
        if (b.Mods != null && b.Mods.Count > 0)
        {
            string ms = "";
            foreach (var kv in ItemGenerator.OrderedMods(b.Mods)) ms += ItemGenerator.FormatMod(kv.Key, kv.Value) + "  ";
            var ml = UiKit.WrapText(ms.Trim(), w, 12);
            for (int i = 0; i < ml.Count && i < 2; i++) { UiKit.DrawText(this, ml[i], x, y, new Color("#8ab0ff"), 12); y += 13; }
        }
        y += 3;
        // applicable affixes & their ilvl tiers
        UiKit.DrawText(this, "可出现的词缀（按物品等级分阶）：", x, y, UiKit.Gold, 12); y += 14;
        string slot = b.Slot;
        int shown = 0;
        foreach (var a in DataRegistry.AffixList)
        {
            if (a == null || a.Tiers == null || a.Tiers.Length == 0) continue;
            bool match = false;
            if (a.Slots != null)
                foreach (var s in a.Slots)
                    if (s == slot || (slot == "offhand" && s == "shield")) { match = true; break; }
            if (!match) continue;
            if (shown >= 4) { UiKit.DrawText(this, $"…… 共 {CountAffixesFor(slot)} 条词缀", x, y, UiKit.Muted, 12); y += 13; break; }
            string tiers = "";
            for (int ti = 0; ti < a.Tiers.Length; ti++)
            {
                var t = a.Tiers[ti];
                if (ti > 0) tiers += " / ";
                tiers += $"Lv{t.Ilvl}:{t.Min:0.#}-{t.Max:0.#}";
            }
            string line = $"{a.Name}[{a.Kind}] {tiers}";
            var ll = UiKit.WrapText(line, w, 12);
            for (int k = 0; k < ll.Count && k < 2; k++) { UiKit.DrawText(this, ll[k], x, y, new Color(0.75f, 0.73f, 0.82f), 12); y += 12; }
            shown++;
        }
        y += 2;
        // unique drops for this base
        var uniques = ItemGenerator.UniquesForBase(id);
        if (uniques.Count > 0)
        {
            UiKit.DrawText(this, "独特形态：", x, y, UiKit.Gold, 12); y += 13;
            foreach (var u in uniques)
            {
                if (y > DetailRect.End.Y - 14) break;
                string nm = Codex.IsUniqueSeen(u.Id) ? u.Name : "？？？";
                UiKit.DrawText(this, $"{nm}（{u.ReqLevel}级）" + (!string.IsNullOrEmpty(u.SetId) ? " [套装]" : ""), x, y, Codex.IsUniqueSeen(u.Id) ? new Color("#ff9a3c") : UiKit.Muted, 12);
                y += 13;
            }
        }
    }

    private static int CountAffixesFor(string slot)
    {
        int n = 0;
        foreach (var a in DataRegistry.AffixList)
        {
            if (a?.Slots == null) continue;
            foreach (var s in a.Slots)
                if (s == slot || (slot == "offhand" && s == "shield")) { n++; break; }
        }
        return n;
    }

    private void DrawUniqueDetail(string id, float x, float y, float w)
    {
        if (!DataRegistry.UniqueMap.TryGetValue(id, out var u)) return;
        if (!Codex.IsUniqueSeen(id)) { DrawLocked(Codex.UniqueHint(), x, y, w); return; }
        UiKit.DrawText(this, u.Name, x, y, UiKit.Gold, 14); y += 18;
        string baseName = DataRegistry.Bases.TryGetValue(u.Base, out var b) ? b.Name : u.Base;
        string cls = string.IsNullOrEmpty(u.ClassReq) ? "全职业" : (DataRegistry.ClassFor(u.ClassReq)?.Name ?? u.ClassReq);
        UiKit.DrawText(this, $"底材 {baseName} · 需求等级 {u.ReqLevel} · {cls}", x, y, UiKit.Muted, 12); y += 15;
        // mods
        string ms = "";
        foreach (var kv in ItemGenerator.OrderedMods(u.Mods)) ms += ItemGenerator.FormatMod(kv.Key, kv.Value) + "  ";
        var ml = UiKit.WrapText(ms.Trim(), w, 12);
        for (int i = 0; i < ml.Count && i < 4; i++) { UiKit.DrawText(this, ml[i], x, y, new Color("#8ab0ff"), 12); y += 13; }
        y += 2;
        if (u.Specials != null && u.Specials.Count > 0)
        {
            UiKit.DrawText(this, "独特特效：", x, y, UiKit.Gold, 12); y += 13;
            foreach (var sp in u.Specials)
            {
                if (sp == null) continue;
                var sl = UiKit.WrapText($"{sp.Name}：{sp.Desc}", w, 12);
                for (int i = 0; i < sl.Count && i < 2; i++) { UiKit.DrawText(this, sl[i], x, y, new Color("#d8a0ff"), 12); y += 13; }
            }
        }
        if (!string.IsNullOrEmpty(u.SetId))
        {
            var setDef = DataRegistry.SetFor(u.SetId);
            if (setDef != null)
            {
                UiKit.DrawText(this, $"套装：{setDef.Name}（{setDef.Pieces?.Count ?? 3} 件）", x, y, UiKit.Gold, 12); y += 13;
                foreach (var p in setDef.Pieces ?? new List<string>())
                {
                    var pd = DataRegistry.UniqueMap.TryGetValue(p, out var pdef) ? pdef : null;
                    bool seen = Codex.IsUniqueSeen(p);
                    UiKit.DrawText(this, $"· {(seen ? pd?.Name ?? p : "？？？")}", x + 4, y, seen ? UiKit.TextCol : UiKit.Muted, 12); y += 13;
                }
                if (setDef.Bonuses != null)
                    foreach (var bonus in setDef.Bonuses)
                    {
                        if (bonus == null || y > DetailRect.End.Y - 14) continue;
                        var parts = new List<string>();
                        foreach (var kv in ItemGenerator.OrderedMods(bonus.Mods)) parts.Add(ItemGenerator.FormatMod(kv.Key, kv.Value));
                        if (bonus.Specials != null) foreach (var sp in bonus.Specials) if (sp != null) parts.Add(sp.Name);
                        UiKit.DrawText(this, $"{bonus.Pieces}件：{string.Join(" · ", parts)}", x, y, new Color("#9ae05a"), 12);
                        y += 13;
                    }
            }
        }
        if (!string.IsNullOrEmpty(u.Flavor) && y <= DetailRect.End.Y - 14)
            UiKit.DrawText(this, u.Flavor, x, y, new Color("#c88a4a"), 12);
    }

    private void DrawSkillDetail(string id, float x, float y, float w)
    {
        if (!DataRegistry.SkillMap.TryGetValue(id, out var def)) return;
        if (!Codex.IsSkillSeen(id)) { DrawLocked(Codex.SkillHint(), x, y, w); return; }
        UiKit.DrawText(this, def.Name, x, y, UiKit.Gold, 14); y += 18;
        string cls = DataRegistry.ClassFor(def.ClassId)?.Name ?? def.ClassId;
        string kind = def.Kind switch { "passive" => "被动", "aura" => "光环", "summon" => "召唤", _ => "主动" };
        string tree = DataRegistry.ClassFor(def.ClassId)?.TreeName(def.Tree) ?? def.Tree;
        UiKit.DrawText(this, $"{cls} · {tree} · {kind} · 需求 Lv{def.ReqLevel} · 上限 {def.MaxRank}", x, y, UiKit.Muted, 12); y += 15;
        if (def.Kind == "active" || def.Kind == "summon")
        {
            UiKit.DrawText(this, $"热键 [{def.Key}]  法力 {def.MpCost:0.#}  冷却 {def.Cooldown:0.0}s  伤害类型 {Combat.TypeName(Combat.ParseType(def.DamageType))}", x, y, UiKit.TextCol, 12); y += 14;
        }
        var dl = UiKit.WrapText(def.Desc ?? "", w, 12);
        for (int i = 0; i < dl.Count && i < 3; i++) { UiKit.DrawText(this, dl[i], x, y, new Color(0.78f, 0.76f, 0.85f), 12); y += 13; }
        y += 2;
        if (def.Prereq != null && def.Prereq.Length > 0)
        {
            string ps = "前置：";
            foreach (var p in def.Prereq) ps += (DataRegistry.SkillMap.TryGetValue(p, out var pd) ? pd.Name : p) + " ";
            UiKit.DrawText(this, ps.Trim(), x, y, UiKit.TextCol, 12); y += 13;
        }
        if (def.Synergies != null && def.Synergies.Count > 0)
        {
            foreach (var sy in def.Synergies)
            {
                if (sy == null || y > DetailRect.End.Y - 14) continue;
                string sn = DataRegistry.SkillMap.TryGetValue(sy.Skill, out var sd) ? sd.Name : sy.Skill;
                UiKit.DrawText(this, $"协同：{sn} {sy.PerRank:0.#}%/级", x, y, new Color("#a0d080"), 12); y += 13;
            }
        }
        if (def.Kind == "passive" && def.Passive != null)
        {
            string ps = "";
            foreach (var kv in def.Passive)
            {
                string pn = ItemGenerator.StatNames.TryGetValue(kv.Key, out var n) ? n : kv.Key;
                ps += $"{pn} +{kv.Value:0.#}/级  ";
            }
            var pl = UiKit.WrapText(ps.Trim(), w, 12);
            for (int i = 0; i < pl.Count && i < 2; i++) { UiKit.DrawText(this, pl[i], x, y, new Color("#8ab0ff"), 12); y += 13; }
        }
        // current rank
        var curData = Game.I?.Data;
        int lvl = curData != null ? curData.SkillLevel(id) : 0;
        string rankText = lvl > 0 ? $"当前等级 {lvl}/{def.MaxRank}" : "尚未学习";
        Color rankCol = lvl > 0 ? UiKit.Green : UiKit.Muted;
        UiKit.DrawText(this, rankText, x, DetailRect.End.Y - 14, rankCol, 12);
    }

    private void DrawGemDetail(string id, float x, float y, float w)
    {
        var g = DataRegistry.Gem(id);
        if (g == null) return;
        if (!Codex.IsGemSeen(id)) { DrawLocked(Codex.GemHint(), x, y, w); return; }
        Color gc = Color.FromHtml(string.IsNullOrEmpty(g.Color) ? "#ffffff" : g.Color);
        UiKit.DrawText(this, g.Name, x, y, gc, 14); y += 18;
        UiKit.DrawText(this, "可镶嵌到任意已打孔装备（G 宝石面板）", x, y, UiKit.Muted, 12); y += 15;
        var dl = UiKit.WrapText(g.Desc ?? "", w, 12);
        for (int i = 0; i < dl.Count && i < 2; i++) { UiKit.DrawText(this, dl[i], x, y, UiKit.TextCol, 12); y += 13; }
        y += 4;
        UiKit.DrawText(this, "镶嵌属性：", x, y, UiKit.Gold, 12); y += 14;
        if (g.Mods != null)
            foreach (var kv in ItemGenerator.OrderedMods(g.Mods))
            {
                UiKit.DrawText(this, ItemGenerator.FormatMod(kv.Key, kv.Value), x, y, new Color("#8ab0ff"), 12); y += 13;
            }
        var gd = Game.I?.Data;
        int held = gd != null && gd.Gems.TryGetValue(id, out int c) ? c : 0;
        UiKit.DrawText(this, $"持有数量：{held}", x, y + 4, UiKit.TextCol, 12);
    }

    private void DrawRunewordDetail(string id, float x, float y, float w)
    {
        var rw = DataRegistry.Runeword(id);
        if (rw == null) return;
        if (!Codex.IsRunewordSeen(id)) { DrawLocked("在带孔装备中按顺序镶入对应符文后解锁", x, y, w); return; }
        UiKit.DrawText(this, rw.Name, x, y, UiKit.Gold, 14); y += 18;
        string runes = "";
        foreach (var rid in rw.Runes ?? new List<string>())
        {
            var g = DataRegistry.Gem(rid);
            runes += (g != null ? g.Name : rid) + " + ";
        }
        if (runes.EndsWith(" + ")) runes = runes.Substring(0, runes.Length - 3);
        string slots = "";
        foreach (var sl in rw.Slots ?? new List<string>())
        {
            string sn = sl switch { "weapon" => "武器", "armor" => "护甲", "helm" => "头盔", "offhand" => "副手", _ => sl };
            slots += (slots.Length > 0 ? " / " : "") + sn;
        }
        UiKit.DrawText(this, $"符文顺序：{runes}", x, y, UiKit.TextCol, 12); y += 14;
        UiKit.DrawText(this, $"适用部位：{slots}", x, y, UiKit.Muted, 12); y += 15;
        var dl = UiKit.WrapText(rw.Desc ?? "", w, 12);
        for (int i = 0; i < dl.Count && i < 4; i++) { UiKit.DrawText(this, dl[i], x, y, new Color("#d8a0ff"), 12); y += 13; }
        y += 4;
        UiKit.DrawText(this, "属性加成：", x, y, UiKit.Gold, 12); y += 14;
        foreach (var kv in ItemGenerator.OrderedMods(rw.Mods))
        {
            if (y > DetailRect.End.Y - 14) break;
            UiKit.DrawText(this, ItemGenerator.FormatMod(kv.Key, kv.Value), x, y, new Color("#8ab0ff"), 12); y += 13;
        }
    }

    private void DrawDropDetail(string sourceId, float x, float y, float w)
    {
        var d = Game.I?.Data;
        int depth = Mathf.Max(1, d?.Depth ?? 1);
        var diff = Difficulty.Current;
        var fm = Game.I?.Level != null && GodotObject.IsInstanceValid(Game.I.Level) ? Game.I.Level.Modifier : null;
        string modNote = fm != null ? $"，环境词缀 {fm.Name}" : "";
        float mf = (d?.ComputeStats().MagicFind ?? 0f) + (fm?.MagicFind ?? 0f);
        int itemIlvl = depth + 1;
        var lines = new List<(string text, Color col)>();
        switch (sourceId)
        {
            case "monster":
                lines.Add(($"普通怪物掉落（当前第 {depth} 层，难度 {diff.Name}{modNote}，MF {mf:0}）", UiKit.Gold));
                lines.Add(($"装备掉落几率：{DropStats.ItemDropChance(false, false, mf, depth, fm) * 100f:0.#}%（金币 72%，药水 10%）", UiKit.TextCol));
                lines.Add(($"宝石/符文几率：{DropStats.GemDropChance(false, false, depth) * 100f:0.#}%", UiKit.TextCol));
                AddRarityLines(lines, mf, false, false);
                break;
            case "elite":
                lines.Add(($"精英怪掉落（当前第 {depth} 层，难度 {diff.Name}{modNote}）", UiKit.Gold));
                lines.Add(($"装备掉落几率：{DropStats.ItemDropChance(false, true, mf, depth, fm) * 100f:0.#}%（金币、药水 32%）", UiKit.TextCol));
                lines.Add(($"宝石/符文几率：{DropStats.GemDropChance(false, true, depth) * 100f:0.#}%", UiKit.TextCol));
                lines.Add(("精英拥有 12 种词缀：狂暴/坚硬/剧毒/炽热/迅捷/古老/奥术/吸血/霜缚/雷鸣/巨像/镀金", UiKit.Muted));
                AddRarityLines(lines, mf, false, true);
                break;
            case "boss":
                lines.Add(($"守层 Boss 掉落（当前第 {depth} 层，难度 {diff.Name}）", UiKit.Gold));
                lines.Add(("必掉：金币（80+）、药水×2、装备×3、宝石/符文 2-3", UiKit.TextCol));
                lines.Add(($"物品等级 +2（当前 {itemIlvl + 2}），装备几率 100%，稀有/独特权重提高", UiKit.TextCol));
                AddRarityLines(lines, mf, true, false);
                break;
            case "chest":
                lines.Add(("宝箱掉落（每层 1 个）", UiKit.Gold));
                lines.Add(($"金币 {15 * (depth + 1)}-{35 * (depth + 1)}、药水×1、装备×2（物品等级 {depth + 2}）", UiKit.TextCol));
                lines.Add(("装备稀有度按普通掉落规则（可出魔法/稀有/独特）", UiKit.Muted));
                break;
            case "altar":
                lines.Add(("供奉祭坛（起始房间）", UiKit.Gold));
                lines.Add(($"治疗：{20 + depth * 5} 金；药水：30 金；祈求装备：{90 + depth * 10} 金", UiKit.TextCol));
                lines.Add(($"祈求装备生成 1 件魔法或稀有装备（物品等级 {depth + 1}，MF +100）", UiKit.TextCol));
                break;
            case "shop":
                lines.Add(("皮普货摊（NPC 商店）", UiKit.Gold));
                lines.Add(("生命药水 30 金 / 灰烬包 120 金（+25 灰烬）", UiKit.TextCol));
                lines.Add(($"随机魔法装备 90 金（物品等级 {depth + 1}）/ 随机稀有装备 220 金（物品等级 {depth + 2}）", UiKit.TextCol));
                lines.Add(("刷新商品 25 金", UiKit.Muted));
                break;
        }
        // dynamic pools
        var bases = DropStats.BasePool(itemIlvl);
        string baseExample = bases.Count > 0 ? bases[0].Name : "无";
        lines.Add(($"当前可掉落底材 {bases.Count} 种（物品等级 {itemIlvl} 起），例：{baseExample}", UiKit.Muted));
        var uniques = DropStats.UniquePool(itemIlvl, d?.ClassId);
        lines.Add(($"当前可掉落独特/套装 {uniques.Count} 件（随深度/难度提高独特掉率）", UiKit.Muted));
        var gems = DropStats.GemPool();
        if (gems.Count > 0)
        {
            string gs = "宝石/符文权重：";
            foreach (var (gem, prob) in gems) gs += $"{gem.Name} {prob * 100f:0}% ";
            lines.Add((gs.Trim(), UiKit.Muted));
        }
        // drop stats summary
        lines.Add(("—— 玩家掉落统计 ——", UiKit.Gold));
        lines.Add(($"累计获得装备：{DropStats.TotalItemsObtained()} 件  普通 {DropStats.RarityCount("normal")} / 魔法 {DropStats.RarityCount("magic")} / 稀有 {DropStats.RarityCount("rare")} / 独特 {DropStats.RarityCount("unique")}", UiKit.TextCol));
        int shown = 0;
        foreach (var kv in d.DropCounts ?? new Dictionary<string, int>())
        {
            if (shown >= 4) break;
            string nm = kv.Key;
            if (DataRegistry.Bases.TryGetValue(kv.Key, out var b)) nm = b.Name;
            else if (kv.Key.StartsWith("unique:") && DataRegistry.UniqueMap.TryGetValue(kv.Key.Substring(7), out var u)) nm = u.Name;
            else if (DataRegistry.Gem(kv.Key) != null) nm = DataRegistry.Gem(kv.Key).Name;
            else if (kv.Key == "normal") nm = "普通装备";
            else if (kv.Key == "magic") nm = "魔法装备";
            else if (kv.Key == "rare") nm = "稀有装备";
            else if (kv.Key == "unique") nm = "独特装备";
            lines.Add(($"· {nm}：已获得 {kv.Value} 次，首次掉落第 {DropStats.FirstDepthOf(kv.Key)} 层", UiKit.TextCol));
            shown++;
        }
        if (shown == 0) lines.Add(("尚未获得任何掉落记录", UiKit.Muted));

        foreach (var (text, col) in lines)
        {
            var wl = UiKit.WrapText(text, w, 12);
            for (int i = 0; i < wl.Count; i++)
            {
                if (y > DetailRect.End.Y - 12) return;
                UiKit.DrawText(this, wl[i], x, y, col, 12);
                y += 12;
            }
        }
    }

    private static void AddRarityLines(List<(string text, Color col)> lines, float mf, bool boss, bool elite)
    {
        var c = DropStats.RarityChances(mf, boss, elite);
        lines.Add(($"稀有度近似概率：普通 {c.normal * 100f:0.#}%  魔法 {c.magic * 100f:0.#}%  稀有 {c.rare * 100f:0.#}%  独特 {c.unique * 100f:0.#}%", UiKit.TextCol));
        lines.Add(($"难度加成：掉落×{Difficulty.Current.DropChance:0.##} 稀有×{Difficulty.Current.RareBonus:0.##} 独特×{Difficulty.Current.UniqueBonus:0.##} MF+{Difficulty.Current.MagicFindBonus:0}", UiKit.Muted));
    }

    private static string AiName(string ai) => ai switch
    {
        "melee" => "近战",
        "ranged" => "远程",
        "erratic" => "飘忽",
        "boss" => "首领",
        _ => ai ?? "近战",
    };

    private static string ResistName(string k) => k switch
    {
        "physical" => "物理", "fire" => "火", "cold" => "冰", "lightning" => "电", "poison" => "毒", "magic" => "魔", _ => k,
    };

    private static string SlotName(string slot) => slot switch
    {
        "weapon" => "武器", "offhand" => "副手", "helm" => "头盔", "armor" => "护甲",
        "gloves" => "手套", "boots" => "靴子", "belt" => "腰带", "amulet" => "护符", "ring" => "戒指", _ => slot,
    };

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position)) { Close(); AcceptEvent(); return; }
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (!TabRects[i].HasPoint(mb.Position)) continue;
                if (i != _tab)
                {
                    _tab = i; _selected = 0; _scroll = 0;
                    AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            for (int i = 0; i < VisibleRows && _scroll + i < _ids.Count; i++)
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
            if (key == Key.B || key == Key.Escape) { Close(); GetViewport().SetInputAsHandled(); return; }
            if (key == Key.Up || key == Key.Down)
            {
                if (_ids.Count == 0) return;
                _selected = (_selected + (key == Key.Up ? -1 : 1) + _ids.Count) % _ids.Count;
                if (_selected < _scroll) _scroll = _selected;
                if (_selected >= _scroll + VisibleRows) _scroll = _selected - VisibleRows + 1;
                AudioManager.I?.PlaySfx("ui_hover", -14f, 0.02f);
                QueueRedraw();
                GetViewport().SetInputAsHandled();
            }
        }
    }
}
