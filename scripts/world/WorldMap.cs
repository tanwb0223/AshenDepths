using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>An uncollected ground drop persisted in its world region (so reload never deletes loot).</summary>
public class WorldPickupSave
{
    /// <summary>0 = item, 1 = gold, 2 = potion.</summary>
    public int Kind;
    public float X, Y;
    public int Gold;
    public ItemInstance Item;
}

/// <summary>Persisted state of one world region (which spawns/chests/shrines/campfires/bosses/drops are consumed).</summary>
public class WorldRegionSave
{
    public List<int> DeadSpawns = new();
    public bool ChestOpened;
    public bool ShrineUsed;
    public bool CampfireRested;
    public bool BossDefeated;
    /// <summary>True while a trial shrine's guards are still being fought (survives region streaming).</summary>
    public bool ShrineTrialActive;
    /// <summary>Indices of trial guards already defeated, so re-activated shrines do not respawn them.</summary>
    public List<int> ShrineTrialDead = new();
    /// <summary>Ground pickups dropped in this region and not yet collected.</summary>
    public List<WorldPickupSave> Pickups = new();
    /// <summary>True once this region's vow stele has been activated (challenge started or cleared).</summary>
    public bool SteleUsed;
    /// <summary>True while the vow stele's guards are still alive (survives region streaming).</summary>
    public bool SteleActive;
    /// <summary>Indices of vow-stele guards already defeated, so re-activated steles do not respawn them.</summary>
    public List<int> SteleDead = new();
    /// <summary>Indices of gather nodes already collected in this region.</summary>
    public List<int> GatheredNodes = new();
    /// <summary>True once the one-time full-exploration reward for this region has been granted.</summary>
    public bool ExplorationRewardClaimed;
    /// <summary>True once this region's bounty champion has been defeated (also yields the vault key).</summary>
    public bool ChampionDefeated;
    /// <summary>True once this region's sealed vault has been opened.</summary>
    public bool VaultOpened;

    public bool IsDead(int spawnIndex) => DeadSpawns != null && DeadSpawns.Contains(spawnIndex);
    public void MarkDead(int spawnIndex)
    {
        if (spawnIndex < 0) return;
        DeadSpawns ??= new List<int>();
        if (!DeadSpawns.Contains(spawnIndex)) DeadSpawns.Add(spawnIndex);
    }
}

/// <summary>One generated region of the open world, laid out on a tile grid.</summary>
public class WorldRegion
{
    public int Depth;
    public int Col, Row;
    public int OriginX, OriginY;
    public DungeonMap Local;
    /// <summary>World-space cell of the border gate leading to Depth + 1 (null for the frontier).</summary>
    public Vector2I? ExitGateCell;
    /// <summary>World-space cell of the border gate from Depth - 1 into this region.</summary>
    public Vector2I? EntranceCell;
    /// <summary>True when the passage from this region to Depth + 1 is open.</summary>
    public bool GateUnlocked = true;

    public Vector2I LocalToWorld(Vector2I c) => new(OriginX + c.X, OriginY + c.Y);
    public Vector2I WorldToLocal(Vector2I c) => new(c.X - OriginX, c.Y - OriginY);
}

/// <summary>
/// One continuous, persistent open-world dungeon map. Regions (formerly "floors") are stamped
/// into a single large grid in a serpentine layout so consecutive depths are always physically
/// adjacent; corridors and boss-gated crossings connect them without ever reloading a level.
/// Inherits DungeonMap so all existing movement, pathfinding, collision and minimap code works
/// against the composite world; the "current region" convenience cells are projected on top.
/// </summary>
public class WorldMap : DungeonMap
{
    public const int RegionSize = 64;
    public const int Cols = 6;
    public const int Rows = 8; // 48 regions (story 1..15 + endless expansion)

    public readonly int Seed;
    public readonly Dictionary<int, WorldRegion> Regions = new();
    public int ActiveDepth = 1;
    /// <summary>Bounding box of tiles changed since the last TileMapLayer sync.</summary>
    public Rect2I DirtyBounds = new(-1, -1, 0, 0);

    public void MarkDirty(int minX, int minY, int maxX, int maxY)
    {
        minX = Math.Clamp(minX, 0, W - 1); minY = Math.Clamp(minY, 0, H - 1);
        maxX = Math.Clamp(maxX, 0, W - 1); maxY = Math.Clamp(maxY, 0, H - 1);
        if (maxX < minX || maxY < minY) return;
        if (DirtyBounds.Size.X <= 0 || DirtyBounds.Size.Y <= 0)
            DirtyBounds = new Rect2I(minX, minY, maxX - minX + 1, maxY - minY + 1);
        else
        {
            int x0 = Math.Min(DirtyBounds.Position.X, minX), y0 = Math.Min(DirtyBounds.Position.Y, minY);
            int x1 = Math.Max(DirtyBounds.End.X - 1, maxX), y1 = Math.Max(DirtyBounds.End.Y - 1, maxY);
            DirtyBounds = new Rect2I(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }
    }

    public void ClearDirty() => DirtyBounds = new Rect2I(-1, -1, 0, 0);

    /// <summary>Inverse of GridOf: depth whose region owns this tile, regardless of generation state.</summary>
    public static int DepthAt(int x, int y)
    {
        if (x < 0 || y < 0) return 0;
        int col = x / RegionSize, row = y / RegionSize;
        if (col >= Cols || row >= Rows) return 0;
        int inRow = (row % 2 == 0) ? col : (Cols - 1 - col);
        return row * Cols + inRow + 1;
    }

    public int DepthAtWorld(Vector2 pos) => DepthAt((int)MathF.Floor(pos.X / Level.Tile), (int)MathF.Floor(pos.Y / Level.Tile));

    public WorldMap(int seed)
    {
        Seed = seed;
        W = Cols * RegionSize;
        H = Rows * RegionSize;
        Tiles = new byte[W, H];
        Explored = new bool[W, H];
        BossFloor = false;
        StartCell = new Vector2I(RegionSize / 2, RegionSize / 2);
        StairsCell = StartCell;
    }

    /// <summary>Snake layout: consecutive depths are always neighbouring regions.</summary>
    public static (int Col, int Row) GridOf(int depth)
    {
        int d = Math.Max(1, depth) - 1;
        int row = d / Cols;
        int inRow = d % Cols;
        int col = (row % 2 == 0) ? inRow : (Cols - 1 - inRow);
        return (col, row % Rows);
    }

    public WorldRegion Region(int depth)
    {
        depth = Mathf.Clamp(depth, 1, Cols * Rows);
        return Regions.TryGetValue(depth, out var r) ? r : null;
    }

    public WorldRegionSave RegionSave(int depth)
    {
        var data = Game.I?.Data;
        if (data == null) return new WorldRegionSave();
        data.RegionStates ??= new Dictionary<int, WorldRegionSave>();
        if (!data.RegionStates.TryGetValue(depth, out var s) || s == null)
        {
            s = new WorldRegionSave();
            data.RegionStates[depth] = s;
        }
        s.DeadSpawns ??= new List<int>();
        s.ShrineTrialDead ??= new List<int>();
        s.Pickups ??= new List<WorldPickupSave>();
        s.SteleDead ??= new List<int>();
        s.GatheredNodes ??= new List<int>();
        return s;
    }

    public bool IsBossDefeated(int depth)
    {
        var data = Game.I?.Data;
        if (data?.RegionStates != null && data.RegionStates.TryGetValue(depth, out var s) && s != null)
            return s.BossDefeated;
        return false;
    }

    public void MarkBossDefeated(int depth)
    {
        RegionSave(depth).BossDefeated = true;
        var r = Region(depth);
        if (r != null)
        {
            r.GateUnlocked = true;
            ApplyGateTiles(r, true);
        }
        // Keep the active Level's tile layers / pathfinding in sync for direct callers as well.
        Game.I?.Level?.SyncDirtyTiles();
    }

    /// <summary>True when the exit gate of the given depth is still sealed by its boss.</summary>
    public bool IsExitLocked(int depth)
    {
        var r = Region(depth);
        return r != null && !r.GateUnlocked;
    }

    /// <summary>
    /// Exploration progress of a region: how many one-time objectives (chest / shrine / campfire /
    /// vow stele / gather nodes / boss) are cleared out of the region's total. Read-only (never
    /// creates a region save entry), so the world map overview can query unvisited regions.
    /// </summary>
    public (int Done, int Total) RegionExploration(int depth)
    {
        var l = Region(depth)?.Local;
        if (l == null) return (0, 0);
        var data = Game.I?.Data;
        WorldRegionSave s = null;
        data?.RegionStates?.TryGetValue(depth, out s);
        s ??= new WorldRegionSave();
        int done = 0, total = 0;
        if (l.ChestCell.HasValue) { total++; if (s.ChestOpened) done++; }
        if (l.ShrineCell.HasValue) { total++; if (s.ShrineUsed && !s.ShrineTrialActive) done++; }
        if (l.CampfireCell.HasValue) { total++; if (s.CampfireRested) done++; }
        if (l.SteleCell.HasValue) { total++; if (s.SteleUsed && !s.SteleActive) done++; }
        if (l.GatherSpots != null)
        {
            total += l.GatherSpots.Count;
            if (s.GatheredNodes != null)
                for (int i = 0; i < l.GatherSpots.Count; i++)
                    if (s.GatheredNodes.Contains(i)) done++;
        }
        if (l.ChampionCell.HasValue) { total++; if (s.ChampionDefeated) done++; }
        if (l.VaultCell.HasValue) { total++; if (s.VaultOpened) done++; }
        if (l.BossCell.HasValue) { total++; if (s.BossDefeated) done++; }
        return (done, total);
    }

    /// <summary>Creates the region (and the path from the previous depth) if not yet generated.</summary>
    public WorldRegion EnsureRegion(int depth)
    {
        depth = Mathf.Clamp(depth, 1, Cols * Rows);
        if (Regions.TryGetValue(depth, out var existing)) return existing;
        if (depth > 1) EnsureRegion(depth - 1);

        var (col, row) = GridOf(depth);
        int ox = col * RegionSize, oy = row * RegionSize;
        var local = DungeonGenerator.Generate(Seed, depth);
        var region = new WorldRegion
        {
            Depth = depth, Col = col, Row = row, OriginX = ox, OriginY = oy, Local = local,
            GateUnlocked = (depth % 3 != 0) || IsBossDefeated(depth),
        };
        Regions[depth] = region;

        StampRegion(region);
        if (depth > 1)
        {
            var prev = Regions[depth - 1];
            ConnectRegions(prev, region);
        }
        // Later corridors can carve through an earlier crossing; gate tiles always win.
        foreach (var r in Regions.Values) ApplyGateTiles(r, r.GateUnlocked);
        return region;
    }

    /// <summary>Generates all regions up to depth (plus one for the visible exit gate).</summary>
    public void EnsureThrough(int depth)
    {
        int upTo = Mathf.Clamp(depth + 1, 1, Cols * Rows);
        for (int d = 1; d <= upTo; d++) EnsureRegion(d);
    }

    private void StampRegion(WorldRegion r)
    {
        var l = r.Local;
        for (int y = 0; y < l.H; y++)
            for (int x = 0; x < l.W; x++)
            {
                byte t = l.Tiles[x, y];
                if (t == 0) continue;
                int gx = r.OriginX + x, gy = r.OriginY + y;
                if (gx < W && gy < H && Tiles[gx, gy] == 0) Tiles[gx, gy] = t;
            }
        MarkDirty(r.OriginX - 1, r.OriginY - 1, r.OriginX + RegionSize, r.OriginY + RegionSize);
    }

    /// <summary>Carves a 3-tile-wide road between the far room of prev and the start room of next.</summary>
    private void ConnectRegions(WorldRegion prev, WorldRegion next)
    {
        Vector2I a = prev.LocalToWorld(prev.Local.StairsCell);
        Vector2I b = next.LocalToWorld(next.Local.StartCell);
        Vector2I gate;
        if (prev.Col != next.Col)
        {
            // horizontal neighbours: cross the shared vertical border. Keep the vertical lanes one
            // tile inside each region's own side so the border crossing exists ONLY across the gate
            // corridor (otherwise the 3-tile vertical lane would leak around a sealed 3-tile gate).
            int dir = next.Col > prev.Col ? 1 : -1;
            int prevEdgeX = dir > 0 ? prev.OriginX + RegionSize - 1 : prev.OriginX;
            int nextEdgeX = dir > 0 ? next.OriginX : next.OriginX + RegionSize - 1;
            int gy = Math.Clamp((a.Y + b.Y) / 2, Math.Max(prev.OriginY, next.OriginY) + 4,
                                Math.Min(prev.OriginY, next.OriginY) + RegionSize - 5);
            int prevLaneX = prevEdgeX - dir;
            int nextLaneX = nextEdgeX + dir;
            CarveH(a.X, prevLaneX, a.Y);
            CarveV(a.Y, gy, prevLaneX);
            CarveH(prevLaneX, nextLaneX, gy);
            CarveV(gy, b.Y, nextLaneX);
            CarveH(nextLaneX, b.X, b.Y);
            gate = new Vector2I(nextEdgeX, gy);
        }
        else
        {
            // vertical neighbours: cross the shared horizontal border; same own-side lane rule.
            int dir = next.Row > prev.Row ? 1 : -1;
            int prevEdgeY = dir > 0 ? prev.OriginY + RegionSize - 1 : prev.OriginY;
            int nextEdgeY = dir > 0 ? next.OriginY : next.OriginY + RegionSize - 1;
            int gx = Math.Clamp((a.X + b.X) / 2, Math.Max(prev.OriginX, next.OriginX) + 4,
                                Math.Min(prev.OriginX, next.OriginX) + RegionSize - 5);
            int prevLaneY = prevEdgeY - dir;
            int nextLaneY = nextEdgeY + dir;
            CarveV(a.Y, prevLaneY, a.X);
            CarveH(a.X, gx, prevLaneY);
            CarveV(prevLaneY, nextLaneY, gx);
            CarveH(gx, b.X, nextLaneY);
            CarveV(nextLaneY, b.Y, b.X);
            gate = new Vector2I(gx, nextEdgeY);
        }
        prev.ExitGateCell = gate;
        next.EntranceCell = gate;
        int bx0 = Math.Min(prev.OriginX, next.OriginX) - 2, by0 = Math.Min(prev.OriginY, next.OriginY) - 2;
        int bx1 = Math.Max(prev.OriginX, next.OriginX) + RegionSize + 2, by1 = Math.Max(prev.OriginY, next.OriginY) + RegionSize + 2;
        MarkDirty(bx0, by0, bx1, by1);
        WallPass(bx0, by0, bx1, by1);
    }

    private void CarveH(int x0, int x1, int y)
    {
        int a = Math.Min(x0, x1), b = Math.Max(x0, x1);
        for (int x = a; x <= b; x++)
            for (int k = -1; k <= 1; k++)
                if (InBounds(x, y + k)) Tiles[x, y + k] = 1;
    }

    private void CarveV(int y0, int y1, int x)
    {
        int a = Math.Min(y0, y1), b = Math.Max(y0, y1);
        for (int y = a; y <= b; y++)
            for (int k = -1; k <= 1; k++)
                if (InBounds(x + k, y)) Tiles[x + k, y] = 1;
    }

    private void WallPass(int minX, int minY, int maxX, int maxY)
    {
        minX = Math.Max(0, minX); minY = Math.Max(0, minY);
        maxX = Math.Min(W - 1, maxX); maxY = Math.Min(H - 1, maxY);
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                if (Tiles[x, y] != 0) continue;
                bool near = false;
                for (int dy = -1; dy <= 1 && !near; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (InBounds(nx, ny) && Tiles[nx, ny] == 1) { near = true; break; }
                    }
                if (near) Tiles[x, y] = 2;
            }
    }

    /// <summary>Locked gates are rendered as solid rubble walls; unlocking carves the 3-tile crossing.</summary>
    public void ApplyGateTiles(WorldRegion r, bool unlocked)
    {
        if (!r.ExitGateCell.HasValue) return;
        var g = r.ExitGateCell.Value;
        bool horizontalCrossing = r.Col != GridOf(r.Depth + 1).Col;
        for (int k = -1; k <= 1; k++)
        {
            int x = g.X + (horizontalCrossing ? 0 : k);
            int y = g.Y + (horizontalCrossing ? k : 0);
            if (!InBounds(x, y)) continue;
            Tiles[x, y] = unlocked ? (byte)1 : (byte)2;
        }
        MarkDirty(g.X - 2, g.Y - 2, g.X + 2, g.Y + 2);
    }

    /// <summary>Depth of the region containing a world tile coordinate (0 when outside any generated region).</summary>
    public int RegionAt(int x, int y)
    {
        int d = DepthAt(x, y);
        return d > 0 && Regions.ContainsKey(d) ? d : 0;
    }

    public int RegionAtWorld(Vector2 pos) => RegionAt((int)MathF.Floor(pos.X / Level.Tile), (int)MathF.Floor(pos.Y / Level.Tile));

    /// <summary>
    /// Projects the active region's points onto this DungeonMap so existing systems (HUD minimap,
    /// input handling, dev harness, pathfinding fallback) refer to the region the player is in.
    /// </summary>
    public void ProjectActiveRegion(int depth)
    {
        depth = Mathf.Clamp(depth, 1, Cols * Rows);
        ActiveDepth = depth;
        var r = EnsureRegion(depth);
        var l = r.Local;
        BossFloor = depth % 3 == 0;
        StartCell = r.LocalToWorld(l.StartCell);
        StairsCell = r.ExitGateCell ?? r.LocalToWorld(l.StairsCell);
        AltarCell = l.AltarCell.HasValue ? r.LocalToWorld(l.AltarCell.Value) : null;
        CampfireCell = l.CampfireCell.HasValue ? r.LocalToWorld(l.CampfireCell.Value) : null;
        NpcCell = l.NpcCell.HasValue ? r.LocalToWorld(l.NpcCell.Value) : null;
        NpcCell2 = l.NpcCell2.HasValue ? r.LocalToWorld(l.NpcCell2.Value) : null;
        ChestCell = l.ChestCell.HasValue ? r.LocalToWorld(l.ChestCell.Value) : null;
        ShrineCell = l.ShrineCell.HasValue ? r.LocalToWorld(l.ShrineCell.Value) : null;
        SteleCell = l.SteleCell.HasValue ? r.LocalToWorld(l.SteleCell.Value) : null;
        ChampionCell = l.ChampionCell.HasValue ? r.LocalToWorld(l.ChampionCell.Value) : null;
        VaultCell = l.VaultCell.HasValue ? r.LocalToWorld(l.VaultCell.Value) : null;
        ChampionBountyId = l.ChampionBountyId ?? "";
        BossCell = l.BossCell.HasValue ? r.LocalToWorld(l.BossCell.Value) : null;
        ModifierId = l.ModifierId ?? "";
    }

    /// <summary>Region display name for HUD / world map.</summary>
    public static string RegionName(int depth)
    {
        if (depth >= 21)
            return DungeonGenerator.PickBoss(depth) switch
            {
                "ash_sovereign" => "烬火王庭",
                "frost_sovereign" => "霜骸王庭",
                _ => "虚空前哨",
            };
        if (depth % 3 == 0)
            return depth switch
            {
                3 or 15 => "灰烬守望台",
                6 or 12 => "血肉屠场",
                _ => "深渊祭坛",
            };
        return depth <= 4 ? "余烬外域" : depth <= 9 ? "腐骨墓廊" : depth <= 15 ? "深渊裂谷" : "无尽边境";
    }
}
