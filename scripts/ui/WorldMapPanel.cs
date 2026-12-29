using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Open-world overview (M): shows the single persistent world's 48 regions as a connected grid,
/// with per-region region name, environment modifier chip, interactive prop pips (available vs
/// consumed), exploration progress bar, plus a hover/click detail card (modifier, boss state,
/// every prop status, reward claim) and global world statistics / legend.
/// </summary>
public partial class WorldMapPanel : Control
{
    private const int Cols = WorldMap.Cols, Rows = WorldMap.Rows;
    private const float CellW = 62f, CellH = 29f, Gap = 4f;
    private const float GridX = 34f, GridY = 55f;
    private static readonly Rect2 Win = new(20, 6, 600, 348);
    private static readonly Rect2 GridRect = new(GridX, GridY, Cols * (CellW + Gap) - Gap, Rows * (CellH + Gap) - Gap);
    private static readonly Rect2 DetailRect = new(434, 55, 176, 260);
    private static readonly WorldRegionSave EmptySave = new();

    /// <summary>Minimap-style pip colour legend shared by the grid pips and the bottom legend row.</summary>
    public static readonly (Color col, string name)[] PipLegend =
    {
        (new Color("#5ad8e0"), "宝箱"), (new Color("#c58cff"), "神龛"), (new Color("#ff9a3c"), "营火"),
        (new Color("#5ae06a"), "祭坛"), (new Color("#ff5a7a"), "石碑"), (new Color("#ffe066"), "采集"),
        (new Color("#ff5a3c"), "悬赏"), (new Color("#ffd45a"), "宝库"), (new Color("#6ad8e8"), "NPC"),
    };

    private int _selectedDepth = 1;
    private int _hoverDepth;

    /// <summary>Snapshot of one region's map info + consumed/claimed flags (read-only, no save mutation).</summary>
    public struct RegionSummary
    {
        public bool Generated, Visited;
        public string Name, ModifierId, ModifierName, ModifierColor, ModifierDesc;
        public bool HasBoss, BossDefeated;
        public string BossName;
        public bool HasChest, ChestOpened, HasShrine, ShrineUsed, HasCampfire, CampfireRested, HasAltar;
        public bool HasStele, SteleUsed, SteleActive;
        public int GatherTotal, GatherDone;
        public int[] GatherKinds;
        public bool[] GatherCollected;
        public bool HasChampion, ChampionDefeated, HasVault, VaultOpened;
        public string ChampionId;
        public int ExplDone, ExplTotal;
        public bool RewardClaimed;
        public string[] Npcs;
    }

    /// <summary>Aggregated world statistics over every visited (discovered) region.</summary>
    public struct WorldStats
    {
        public int Visited, TotalRegions;
        public int BossRegions, BossesDefeated;
        public int StelesTotal, StelesSolved;
        public int GatherTotal, GatherDone;
        public int ChampionsTotal, ChampionsDefeated;
        public int VaultsTotal, VaultsOpened;
        public int ExplDone, ExplTotal;
    }

    public int SelectedDepth => _selectedDepth;
    public int HoverDepth => _hoverDepth;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    public void Open()
    {
        var level = Game.I?.Level;
        if (level != null && IsInstanceValid(level) && !level.BossRushMode)
        {
            int cap = Mathf.Clamp(Game.I.Data.MaxDepth, 1, Cols * Rows);
            level.Map.EnsureThrough(cap);
            level.SyncDirtyTiles();
            _selectedDepth = Mathf.Clamp(level.Depth, 1, Cols * Rows);
        }
        _hoverDepth = 0;
        Visible = true;
        QueueRedraw();
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        AudioManager.I?.PlaySfx("ui_click", -10f, 0.02f);
    }

    // ------------------------------------------------------------------ geometry helpers

    /// <summary>Grid column/row (serpentine layout, identical to WorldMap.GridOf).</summary>
    public static Vector2I GridPos(int depth)
    {
        int d = Mathf.Clamp(depth, 1, Cols * Rows) - 1;
        int row = d / Cols, inRow = d % Cols;
        int col = (row % 2 == 0) ? inRow : (Cols - 1 - inRow);
        return new Vector2I(col, row);
    }

    public static Rect2 CellRect(int depth)
    {
        var g = GridPos(depth);
        return new Rect2(GridX + g.X * (CellW + Gap), GridY + g.Y * (CellH + Gap), CellW, CellH);
    }

    /// <summary>Depth of the grid cell under a panel-local point (0 when none).</summary>
    public static int DepthAt(Vector2 pos)
    {
        for (int d = 1; d <= Cols * Rows; d++)
            if (CellRect(d).HasPoint(pos)) return d;
        return 0;
    }

    // ------------------------------------------------------------------ data helpers

    /// <summary>Read-only summary of one region (never creates a RegionStates entry).</summary>
    public static RegionSummary Summarize(WorldMap map, SaveData data, int depth)
    {
        var info = new RegionSummary { Name = "" };
        if (map == null) return info;
        depth = Mathf.Clamp(depth, 1, Cols * Rows);
        info.Name = WorldMap.RegionName(depth);
        var r = map.Region(depth);
        if (r == null) return info;
        info.Generated = true;
        WorldRegionSave s = null;
        data?.RegionStates?.TryGetValue(depth, out s);
        s ??= EmptySave;
        info.Visited = data != null && (depth <= data.MaxDepth || (data.RegionStates != null && data.RegionStates.ContainsKey(depth)));
        var l = r.Local;
        if (l == null) return info;
        var mod = DataRegistry.Modifier(l.ModifierId);
        if (mod != null)
        {
            info.ModifierId = mod.Id ?? "";
            info.ModifierName = mod.Name ?? "";
            info.ModifierColor = string.IsNullOrEmpty(mod.Color) ? "#c8a860" : mod.Color;
            info.ModifierDesc = mod.Desc ?? "";
        }
        info.HasBoss = l.BossCell.HasValue;
        if (info.HasBoss)
        {
            var bdef = DataRegistry.Monsters.TryGetValue(DungeonGenerator.PickBoss(depth), out var md) ? md : null;
            info.BossName = bdef != null ? bdef.Name : "守关首领";
            info.BossDefeated = s.BossDefeated;
        }
        info.HasChest = l.ChestCell.HasValue; info.ChestOpened = s.ChestOpened;
        info.HasShrine = l.ShrineCell.HasValue; info.ShrineUsed = s.ShrineUsed;
        info.HasCampfire = l.CampfireCell.HasValue; info.CampfireRested = s.CampfireRested;
        info.HasAltar = l.AltarCell.HasValue;
        info.HasStele = l.SteleCell.HasValue; info.SteleUsed = s.SteleUsed; info.SteleActive = s.SteleActive;
        if (l.GatherSpots != null && l.GatherSpots.Count > 0)
        {
            info.GatherTotal = l.GatherSpots.Count;
            info.GatherKinds = new int[info.GatherTotal];
            info.GatherCollected = new bool[info.GatherTotal];
            for (int i = 0; i < info.GatherTotal; i++)
            {
                info.GatherKinds[i] = l.GatherSpots[i].Kind;
                info.GatherCollected[i] = s.GatheredNodes != null && s.GatheredNodes.Contains(i);
                if (info.GatherCollected[i]) info.GatherDone++;
            }
        }
        info.HasChampion = l.ChampionCell.HasValue;
        info.ChampionId = l.ChampionBountyId ?? "";
        info.ChampionDefeated = s.ChampionDefeated;
        info.HasVault = l.VaultCell.HasValue;
        info.VaultOpened = s.VaultOpened;
        var (done, total) = map.RegionExploration(depth);
        info.ExplDone = done;
        info.ExplTotal = total;
        info.RewardClaimed = s.ExplorationRewardClaimed;
        if (info.Visited && data != null)
        {
            var ids = Story.NpcsForFloor(depth, data.ClassId, map.Seed);
            var names = new List<string>();
            foreach (var id in ids)
            {
                var nd = DataRegistry.Npc(id);
                if (nd != null) names.Add(nd.Name);
            }
            info.Npcs = names.ToArray();
        }
        return info;
    }

    /// <summary>Aggregated statistics over every region the player has discovered.</summary>
    public static WorldStats ComputeStats(WorldMap map, SaveData data)
    {
        var st = new WorldStats { TotalRegions = Cols * Rows };
        if (map == null || data == null) return st;
        for (int d = 1; d <= Cols * Rows; d++)
        {
            var info = Summarize(map, data, d);
            if (!info.Generated || !info.Visited) continue;
            st.Visited++;
            if (info.HasBoss)
            {
                st.BossRegions++;
                if (info.BossDefeated) st.BossesDefeated++;
            }
            if (info.HasStele)
            {
                st.StelesTotal++;
                if (info.SteleUsed && !info.SteleActive) st.StelesSolved++;
            }
            st.GatherTotal += info.GatherTotal;
            st.GatherDone += info.GatherDone;
            if (info.HasChampion)
            {
                st.ChampionsTotal++;
                if (info.ChampionDefeated) st.ChampionsDefeated++;
            }
            if (info.HasVault)
            {
                st.VaultsTotal++;
                if (info.VaultOpened) st.VaultsOpened++;
            }
            st.ExplDone += info.ExplDone;
            st.ExplTotal += info.ExplTotal;
        }
        return st;
    }

    // ------------------------------------------------------------------ input / hover

    public override void _Process(double delta)
    {
        if (!Visible) return;
        int hd = DepthAt(GetLocalMousePosition());
        if (hd != _hoverDepth)
        {
            _hoverDepth = hd;
            if (hd > 0) AudioManager.I?.PlaySfx("ui_hover", -16f, 0.02f);
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position)) { Close(); AcceptEvent(); return; }
            int d = DepthAt(mb.Position);
            if (d > 0)
            {
                if (_selectedDepth != d)
                {
                    _selectedDepth = d;
                    AudioManager.I?.PlaySfx("ui_click", -12f, 0.02f);
                }
                QueueRedraw();
            }
            AcceptEvent();
        }
    }

    // ------------------------------------------------------------------ drawing

    public override void _Draw()
    {
        var data = Game.I?.Data;
        var level = Game.I?.Level;
        if (data == null) return;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.03f, 0.02f, 0.06f, 0.94f));
        PanelKit.DrawWindow(this, Win, "灰烬深渊 · 开放世界总览");

        bool noWorld = level == null || !IsInstanceValid(level) || level.Map == null || level.BossRushMode;
        if (noWorld)
        {
            UiKit.DrawText(this, "试炼塔中不显示开放世界地图", 320, 170, UiKit.Muted, 12, align: 1);
            UiKit.DrawText(this, "M / Esc 关闭", 320, 190, UiKit.Muted, 10, align: 1);
            return;
        }
        var map = level.Map;
        int curDepth = Mathf.Clamp(level.Depth, 1, Cols * Rows);
        var stats = ComputeStats(map, data);
        int explPct = stats.ExplTotal > 0 ? Mathf.RoundToInt(stats.ExplDone * 100f / stats.ExplTotal) : 0;
        UiKit.DrawText(this,
            $"已探索区域 {stats.Visited}/{stats.TotalRegions}    已击败首领 {stats.BossesDefeated}/{stats.BossRegions}    誓约石碑 {stats.StelesSolved}/{stats.StelesTotal}    采集点 {stats.GatherDone}/{stats.GatherTotal}",
            GridX, 31, UiKit.TextCol, 9);
        UiKit.DrawText(this,
            $"悬赏精英 {stats.ChampionsDefeated}/{stats.ChampionsTotal}    秘藏宝库 {stats.VaultsOpened}/{stats.VaultsTotal}    区域探索 {stats.ExplDone}/{stats.ExplTotal}（{explPct}%）    当前：第 {curDepth} 区 · {WorldMap.RegionName(curDepth)}",
            GridX, 42, UiKit.TextCol, 9);

        // connectors behind the cells
        for (int d = 1; d < Cols * Rows; d++)
        {
            if (map.Region(d) == null || map.Region(d + 1) == null) continue;
            var a = CellRect(d);
            var b = CellRect(d + 1);
            var ga = GridPos(d);
            var gb = GridPos(d + 1);
            Vector2 from, to;
            if (ga.Y != gb.Y)
            {
                from = new Vector2(a.Position.X + a.Size.X * 0.5f, a.End.Y);
                to = new Vector2(b.Position.X + b.Size.X * 0.5f, b.Position.Y);
            }
            else if (gb.X > ga.X)
            {
                from = new Vector2(a.End.X, a.Position.Y + a.Size.Y * 0.5f);
                to = new Vector2(b.Position.X, b.Position.Y + b.Size.Y * 0.5f);
            }
            else
            {
                from = new Vector2(a.Position.X, a.Position.Y + a.Size.Y * 0.5f);
                to = new Vector2(b.End.X, b.Position.Y + b.Size.Y * 0.5f);
            }
            bool locked = map.IsExitLocked(d);
            DrawLine(from, to, locked ? new Color("#b04a4a") : new Color(0.78f, 0.62f, 0.32f, 0.85f), 1.5f);
        }

        int showDepth = _hoverDepth > 0 ? _hoverDepth : _selectedDepth;
        for (int d = 1; d <= Cols * Rows; d++)
        {
            var info = Summarize(map, data, d);
            DrawCell(d, info, curDepth, d == showDepth);
        }
        DrawDetail(map, data, showDepth);
        DrawLegend();
    }

    private void DrawCell(int depth, RegionSummary info, int curDepth, bool highlighted)
    {
        var rect = CellRect(depth);
        bool current = depth == curDepth;
        if (!info.Generated)
        {
            DrawRect(rect, new Color(0.055f, 0.05f, 0.095f, 0.55f));
            DrawRect(rect, new Color(0.16f, 0.15f, 0.24f, 0.55f), false, 1f);
            UiKit.DrawText(this, depth.ToString(), rect.Position.X + 3, rect.Position.Y + 1, new Color(0.34f, 0.32f, 0.42f), 9);
            return;
        }
        bool visited = info.Visited;
        Color fill;
        if (current) fill = new Color(0.34f, 0.30f, 0.16f, 0.95f);
        else if (!visited) fill = new Color(0.10f, 0.095f, 0.16f, 0.88f);
        else if (info.RewardClaimed) fill = new Color(0.13f, 0.21f, 0.15f, 0.92f);
        else if (info.HasBoss) fill = new Color(0.30f, 0.12f, 0.16f, 0.92f);
        else fill = new Color(0.16f, 0.15f, 0.24f, 0.92f);
        DrawRect(rect, fill);
        Color border;
        float bw = 1f;
        if (current) { border = UiKit.Gold; bw = 2f; }
        else if (highlighted) { border = new Color("#ffe9a8"); bw = 2f; }
        else if (info.HasBoss && info.BossDefeated) border = UiKit.Green;
        else if (info.HasBoss) border = UiKit.Red;
        else border = visited ? new Color("#6a6488") : new Color("#3a3650");
        DrawRect(rect, border, false, bw);

        UiKit.DrawText(this, depth.ToString(), rect.Position.X + 3, rect.Position.Y + 1,
            current ? UiKit.Gold : (visited ? UiKit.TextCol : UiKit.Muted), 9);
        if (visited)
        {
            string nm = Hud.FitText(info.Name, 9, CellW - 24f);
            UiKit.DrawText(this, nm, rect.Position.X + 17, rect.Position.Y + 1,
                info.RewardClaimed ? new Color("#c8f0c0") : new Color(0.82f, 0.80f, 0.90f), 9);
            if (!string.IsNullOrEmpty(info.ModifierId))
            {
                var mc = Color.FromHtml(string.IsNullOrEmpty(info.ModifierColor) ? "#c8a860" : info.ModifierColor);
                DrawRect(new Rect2(rect.End.X - 8, rect.Position.Y + 3, 4, 4), mc);
            }
            DrawPips(rect, info);
            if (info.ExplTotal > 0)
            {
                float barX = rect.Position.X + 3f, barY = rect.End.Y - 5f, barW = CellW - 6f;
                DrawRect(new Rect2(barX, barY, barW, 2), new Color(0f, 0f, 0f, 0.55f));
                float pct = Mathf.Clamp((float)info.ExplDone / info.ExplTotal, 0f, 1f);
                if (pct > 0f)
                    DrawRect(new Rect2(barX, barY, barW * pct, 2), pct >= 1f ? new Color("#7ae06a") : new Color("#ffd84a"));
            }
        }
        else
        {
            UiKit.DrawText(this, "未探索", rect.Position.X + 17, rect.Position.Y + 1, new Color(0.42f, 0.40f, 0.52f), 9);
        }
    }

    private void DrawPips(Rect2 rect, RegionSummary info)
    {
        int idx = 0;
        void Pip(bool lit, Color col)
        {
            DrawRect(new Rect2(rect.Position.X + 4f + idx * 5f, rect.Position.Y + 13f, 4, 4),
                lit ? col : new Color(0.25f, 0.23f, 0.31f, 0.9f));
            idx++;
        }
        if (info.HasChest) Pip(!info.ChestOpened, new Color("#5ad8e0"));
        if (info.HasShrine) Pip(!info.ShrineUsed, new Color("#c58cff"));
        if (info.HasCampfire) Pip(!info.CampfireRested, new Color("#ff9a3c"));
        if (info.HasAltar) Pip(true, new Color("#5ae06a"));
        if (info.HasStele) Pip(!info.SteleUsed, new Color("#ff5a7a"));
        if (info.GatherKinds != null)
        {
            for (int gi = 0; gi < info.GatherKinds.Length; gi++)
            {
                var gc = info.GatherKinds[gi] == 0 ? new Color("#ffe066") : info.GatherKinds[gi] == 1 ? new Color("#ff9a3c") : new Color("#8ae06a");
                Pip(info.GatherCollected == null || gi >= info.GatherCollected.Length || !info.GatherCollected[gi], gc);
            }
        }
        if (info.HasChampion) Pip(!info.ChampionDefeated, new Color("#ff5a3c"));
        if (info.HasVault) Pip(!info.VaultOpened, new Color("#ffd45a"));
        if (info.Npcs != null)
            for (int ni = 0; ni < info.Npcs.Length && ni < 2; ni++) Pip(true, new Color("#6ad8e8"));
    }

    private void DrawDetail(WorldMap map, SaveData data, int depth)
    {
        var rect = DetailRect;
        DrawRect(rect, new Color(0.05f, 0.045f, 0.09f, 0.82f));
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y, rect.Size.X, 1), new Color(0.26f, 0.23f, 0.38f, 0.85f));
        float x = rect.Position.X + 7f, y = rect.Position.Y + 5f, w = rect.Size.X - 14f;
        var info = Summarize(map, data, depth);
        UiKit.DrawText(this, $"第 {depth} 区{(info.Visited ? " · " + info.Name : "")}", x, y, UiKit.Gold, 12);
        y += 16f;
        if (!info.Generated || !info.Visited)
        {
            UiKit.DrawText(this, info.Generated ? "尚未探索" : "未知区域", x, y, UiKit.Muted, 10);
            y += 14f;
            UiKit.DrawText(this, "探索更深处以解锁区域情报。", x, y, UiKit.Muted, 9);
            return;
        }
        var modCol = string.IsNullOrEmpty(info.ModifierId) ? UiKit.Muted : Color.FromHtml(string.IsNullOrEmpty(info.ModifierColor) ? "#c8a860" : info.ModifierColor);
        UiKit.DrawText(this, string.IsNullOrEmpty(info.ModifierId) ? "环境词缀：无" : $"环境词缀：{info.ModifierName}", x, y, modCol, 10);
        y += 12f;
        if (!string.IsNullOrEmpty(info.ModifierDesc))
        {
            var ml = UiKit.WrapText(info.ModifierDesc, w, 9);
            for (int i = 0; i < ml.Count && i < 2; i++)
            {
                UiKit.DrawText(this, ml[i], x, y, new Color(0.72f, 0.70f, 0.80f), 9);
                y += 10f;
            }
        }
        y += 2f;
        if (info.HasBoss)
        {
            UiKit.DrawText(this, $"守关首领：{info.BossName}", x, y, info.BossDefeated ? UiKit.Green : new Color("#ff8a6a"), 10);
            y += 12f;
            UiKit.DrawText(this, info.BossDefeated ? "状态：已击败 · 关隘已开启" : "状态：未击败 · 关隘封锁中", x, y, UiKit.Muted, 9);
            y += 12f;
        }
        else
        {
            UiKit.DrawText(this, "守关首领：无（普通区域）", x, y, UiKit.Muted, 10);
            y += 14f;
        }
        int pct = info.ExplTotal > 0 ? Mathf.RoundToInt(info.ExplDone * 100f / info.ExplTotal) : 0;
        UiKit.DrawText(this, $"探索度：{info.ExplDone}/{info.ExplTotal}（{pct}%）{(info.RewardClaimed ? " · 奖励已领" : "")}",
            x, y, info.RewardClaimed ? UiKit.Green : UiKit.TextCol, 10);
        y += 13f;
        DrawRect(new Rect2(x, y, w, 3), new Color(0f, 0f, 0f, 0.55f));
        float fp = info.ExplTotal > 0 ? Mathf.Clamp((float)info.ExplDone / info.ExplTotal, 0f, 1f) : 0f;
        if (fp > 0f) DrawRect(new Rect2(x, y, w * fp, 3), fp >= 1f ? new Color("#7ae06a") : new Color("#ffd84a"));
        y += 9f;

        // prop status list
        y = DrawPropLine(x, y, "宝箱", !info.HasChest ? "无" : info.ChestOpened ? "已开启" : "未开启",
            !info.HasChest || info.ChestOpened ? UiKit.Muted : new Color("#5ad8e0"));
        y = DrawPropLine(x, y, "神龛", !info.HasShrine ? "无" : info.ShrineUsed ? "已使用" : "可祈福",
            !info.HasShrine || info.ShrineUsed ? UiKit.Muted : new Color("#c58cff"));
        y = DrawPropLine(x, y, "营火", !info.HasCampfire ? "无" : info.CampfireRested ? "已休整" : "可休整",
            !info.HasCampfire || info.CampfireRested ? UiKit.Muted : new Color("#ff9a3c"));
        y = DrawPropLine(x, y, "祭坛", info.HasAltar ? "可用" : "无", info.HasAltar ? new Color("#5ae06a") : UiKit.Muted);
        y = DrawPropLine(x, y, "誓约石碑",
            !info.HasStele ? "无" : info.SteleActive ? "试炼进行中" : info.SteleUsed ? "已达成" : "未触碰",
            !info.HasStele ? UiKit.Muted : info.SteleActive ? new Color("#ff7a96") : info.SteleUsed ? UiKit.Muted : new Color("#ff5a7a"));
        y = DrawPropLine(x, y, "采集点",
            info.GatherTotal <= 0 ? "无" : info.GatherDone >= info.GatherTotal ? $"已采完 {info.GatherDone}/{info.GatherTotal}" : $"{info.GatherDone}/{info.GatherTotal} 已采集",
            info.GatherTotal > 0 && info.GatherDone >= info.GatherTotal ? UiKit.Muted : new Color("#ffe066"));
        var bounty = DataRegistry.Bounty(info.ChampionId);
        string champValue = !info.HasChampion ? "无"
            : info.ChampionDefeated ? $"已击败{(bounty != null ? "（" + bounty.Name + "）" : "")}（密钥已得）"
            : $"未击败{(bounty != null ? "（" + bounty.Name + "）" : "")}";
        y = DrawPropLine(x, y, "悬赏精英", champValue,
            !info.HasChampion ? UiKit.Muted : info.ChampionDefeated ? UiKit.Green : new Color("#ff5a3c"));
        string vaultValue = !info.HasVault ? "无"
            : info.VaultOpened ? "已开启"
            : info.ChampionDefeated ? "可开启（密钥已得）" : "未开启（需击败悬赏精英）";
        y = DrawPropLine(x, y, "秘藏宝库", vaultValue,
            !info.HasVault ? UiKit.Muted : info.VaultOpened ? UiKit.Gold : info.ChampionDefeated ? new Color("#ffd45a") : new Color("#b08a5a"));

        // NPC roster (wrapped to the card width)
        string npcText = info.Npcs != null && info.Npcs.Length > 0 ? string.Join("、", info.Npcs) : "无";
        var nl = UiKit.WrapText("NPC：" + npcText, w, 9);
        for (int i = 0; i < nl.Count && i < 2; i++)
        {
            UiKit.DrawText(this, nl[i], x, y, info.Npcs != null && info.Npcs.Length > 0 ? new Color("#6ad8e8") : UiKit.Muted, 9);
            y += 10f;
        }
    }

    private float DrawPropLine(float x, float y, string label, string value, Color valueCol)
    {
        UiKit.DrawText(this, label + "：", x, y, UiKit.Muted, 9);
        UiKit.DrawText(this, value, x + 48f, y, valueCol, 9);
        return y + 11f;
    }

    private void DrawLegend()
    {
        float x = GridX, y = 319f;
        foreach (var (col, name) in PipLegend)
        {
            DrawRect(new Rect2(x, y + 2, 5, 5), col);
            UiKit.DrawText(this, name, x + 8, y, new Color(0.82f, 0.80f, 0.90f), 9);
            x += 8 + name.Length * 9 + 6;
        }
        UiKit.DrawText(this, "亮=可用 暗=已消耗 · 底条=区域探索度 · 金框=当前位置 · 红/绿=首领未败/已败 · M/Esc 关闭 · 点击选中区域 · 悬停预览", GridX, 332, UiKit.Muted, 9);
    }
}
