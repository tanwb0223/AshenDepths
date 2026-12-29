using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Open-world overview (M): shows the single persistent world's regions as a connected map,
/// with the hero's location, discovered regions, boss-gated crossings and the deepest reached area.
/// </summary>
public partial class WorldMapPanel : Control
{
    private const int CellW = 46, CellH = 34, Gap = 5;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Open()
    {
        var level = Game.I?.Level;
        if (level != null && IsInstanceValid(level) && !level.BossRushMode)
        {
            int cap = Mathf.Clamp(Game.I.Data.MaxDepth, 1, WorldMap.Cols * WorldMap.Rows);
            level.Map.EnsureThrough(cap);
            level.SyncDirtyTiles();
        }
        Visible = true;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I?.Data;
        var level = Game.I?.Level;
        if (data == null) return;
        // backdrop
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.03f, 0.02f, 0.06f, 0.94f));
        UiKit.DrawBox(this, "ui/panel.png", new Rect2(28, 20, 584, 320), 8);
        UiKit.DrawText(this, "灰烬深渊 · 开放世界地图", 320, 32, UiKit.Gold, 18, outline: true, align: 1);
        UiKit.DrawText(this, "按 M / Esc 关闭 · 区域间无缝通行，无需切换楼层", 320, 54, UiKit.Muted, 10, align: 1);

        if (level == null || !IsInstanceValid(level) || level.Map == null || level.BossRushMode)
        {
            UiKit.DrawText(this, "试炼塔中不显示开放世界地图", 320, 180, UiKit.Muted, 12, align: 1);
            return;
        }
        var map = level.Map;
        int rows = WorldMap.Rows, cols = WorldMap.Cols;
        int totalW = cols * (CellW + Gap) - Gap;
        int totalH = rows * (CellH + Gap) - Gap;
        float scale = Mathf.Min(1f, Mathf.Min(480f / totalW, 220f / totalH));
        float ox = 320 - totalW * scale * 0.5f;
        float oy = 80;
        int playerDepth = map.DepthAtWorld(level.Player != null && IsInstanceValid(level.Player)
            ? level.Player.Position : new Vector2(data.WorldX, data.WorldY));
        int curDepth = level.Depth;

        for (int row = 0; row < rows; row++)
            for (int inRow = 0; inRow < cols; inRow++)
            {
                int col = (row % 2 == 0) ? inRow : (cols - 1 - inRow);
                int depth = row * cols + inRow + 1;
                var r = map.Region(depth);
                var rect = new Rect2(ox + (col * (CellW + Gap)) * scale, oy + (row * (CellH + Gap)) * scale,
                                     CellW * scale, CellH * scale);
                if (r == null)
                {
                    DrawRect(rect, new Color(0.08f, 0.07f, 0.12f, 0.6f));
                    DrawRect(rect, new Color(0.22f, 0.20f, 0.28f, 0.5f), false, 1f);
                    continue;
                }
                bool boss = depth % 3 == 0;
                bool cleared = boss && map.IsBossDefeated(depth);
                var fill = depth == curDepth ? new Color(0.34f, 0.30f, 0.16f, 0.95f)
                    : boss ? new Color(0.30f, 0.12f, 0.16f, 0.9f)
                    : new Color(0.16f, 0.15f, 0.24f, 0.9f);
                DrawRect(rect, fill);
                Color border = depth == playerDepth ? UiKit.Gold
                    : cleared ? UiKit.Green
                    : boss ? UiKit.Red : new Color("#55506a");
                DrawRect(rect, border, false, depth == playerDepth ? 2f : 1f);
                UiKit.DrawText(this, depth.ToString(), rect.Position.X + rect.Size.X * 0.5f,
                    rect.Position.Y + rect.Size.Y * 0.5f - 6, UiKit.TextCol, 10, align: 1);
                if (boss)
                    UiKit.DrawText(this, cleared ? "✓" : "☠", rect.Position.X + rect.Size.X * 0.5f,
                        rect.Position.Y + rect.Size.Y * 0.5f + 4, cleared ? UiKit.Green : UiKit.Orange, 9, align: 1);
                // one-time exploration progress bar along the bottom of the cell
                var (explDone, explTotal) = map.RegionExploration(depth);
                if (explTotal > 0)
                {
                    float barY = rect.End.Y - 3f;
                    float barW = rect.Size.X - 4f;
                    DrawRect(new Rect2(rect.Position.X + 2, barY, barW, 2), new Color(0f, 0f, 0f, 0.5f));
                    float pct = Mathf.Clamp((float)explDone / explTotal, 0f, 1f);
                    if (pct > 0f)
                        DrawRect(new Rect2(rect.Position.X + 2, barY, barW * pct, 2), pct >= 1f ? new Color("#7ae06a") : new Color("#ffd84a"));
                }
                // draw the physical connector to the next region
                var next = depth < WorldMap.Cols * WorldMap.Rows ? map.Region(depth + 1) : null;
                if (next != null && next.Depth != r.Depth)
                {
                    bool right = next.Col != r.Col;
                    Vector2 from = right ? new Vector2(rect.End.X, rect.Position.Y + rect.Size.Y * 0.5f)
                                         : new Vector2(rect.Position.X + rect.Size.X * 0.5f, rect.End.Y);
                    Vector2 to = right
                        ? new Vector2(ox + (next.Col * (CellW + Gap)) * scale,
                                      oy + (next.Row * (CellH + Gap)) * scale + CellH * scale * 0.5f)
                        : new Vector2(ox + (next.Col * (CellW + Gap)) * scale + CellW * scale * 0.5f,
                                      oy + (next.Row * (CellH + Gap)) * scale);
                    DrawLine(from, to, map.IsExitLocked(depth) ? new Color("#b04a4a") : UiKit.Gold, 1.5f);
                }
            }
        var (curDone, curTotal) = map.RegionExploration(curDepth);
        int curPct = curTotal > 0 ? Mathf.RoundToInt(curDone * 100f / curTotal) : 0;
        UiKit.DrawText(this, $"当前：第 {curDepth} 层 · {WorldMap.RegionName(curDepth)}    探索度 {curDone}/{curTotal}（{curPct}%）    最深：第 {data.MaxDepth} 层",
            320, 312, UiKit.TextCol, 11, align: 1);
        UiKit.DrawText(this, "金色=当前位置   红色=守关首领   绿色=已击败   红线=关隘封印   金线=可通行   底条=区域探索度",
            320, 326, UiKit.Muted, 9, align: 1);
    }
}
