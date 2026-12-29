using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

public class Room
{
    public int X, Y, W, H;
    public string Kind = "normal"; // start, normal, treasure, boss
    public int CX => X + W / 2;
    public int CY => Y + H / 2;
    public bool Contains(int x, int y) => x >= X && x < X + W && y >= Y && y < Y + H;
    public Rect2I Rect => new(X, Y, W, H);
}

public class MonsterSpawn
{
    public Vector2I Cell;
    public string MonsterId;
    public bool Elite;
}

/// <summary>One-time collectible resource node (0 = ore vein, 1 = ember crystal, 2 = herb).</summary>
public class GatherSpot
{
    public Vector2I Cell;
    public int Kind;
}

public class DungeonMap
{
    public int W, H;
    public byte[,] Tiles; // 0 = void, 1 = floor, 2 = wall
    public List<Room> Rooms = new();
    public Vector2I StartCell;
    public Vector2I StairsCell;
    public bool[,] Explored;
    public List<MonsterSpawn> Spawns = new();
    public List<Vector2I> Torches = new();
    public Vector2I? ChestCell;
    public Vector2I? ShrineCell;
    /// <summary>Vow stele challenge location (one per region at most).</summary>
    public Vector2I? SteleCell;
    /// <summary>One-time collectible resource nodes scattered across the region.</summary>
    public List<GatherSpot> GatherSpots = new();
    /// <summary>Bounty champion encounter location (one per region at most).</summary>
    public Vector2I? ChampionCell;
    /// <summary>Bounty id of this region's champion (empty when absent).</summary>
    public string ChampionBountyId = "";
    /// <summary>Sealed vault location (one per region at most); its key drops from the region champion.</summary>
    public Vector2I? VaultCell;
    /// <summary>Per-floor environment modifier id (empty on floor 1).</summary>
    public string ModifierId = "";
    public Vector2I? AltarCell;
    public Vector2I? BossCell;
    public bool BossFloor;
    // v5 story: campfire + NPC slots in the start room
    public Vector2I? CampfireCell;
    public Vector2I? NpcCell;
    public Vector2I? NpcCell2;

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
    public bool IsFloor(int x, int y) => InBounds(x, y) && Tiles[x, y] == 1;
    public bool IsWall(int x, int y) => InBounds(x, y) && Tiles[x, y] == 2;
    public bool IsBlocked(int x, int y) => !IsFloor(x, y);

    public Vector2 CellCenter(Vector2I c) => new(c.X * Level.Tile + Level.Tile * 0.5f, c.Y * Level.Tile + Level.Tile * 0.5f);
    public Vector2I WorldToCell(Vector2 p) => new((int)MathF.Floor(p.X / Level.Tile), (int)MathF.Floor(p.Y / Level.Tile));

    /// <summary>Circle vs grid collision test.</summary>
    public bool IsBlockedAt(Vector2 pos, float radius)
    {
        int minX = (int)MathF.Floor((pos.X - radius) / Level.Tile);
        int maxX = (int)MathF.Floor((pos.X + radius) / Level.Tile);
        int minY = (int)MathF.Floor((pos.Y - radius) / Level.Tile);
        int maxY = (int)MathF.Floor((pos.Y + radius) / Level.Tile);
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                if (IsFloor(x, y)) continue;
                // closest point on cell rect to circle center
                float cx = Math.Clamp(pos.X, x * Level.Tile, x * Level.Tile + Level.Tile);
                float cy = Math.Clamp(pos.Y, y * Level.Tile, y * Level.Tile + Level.Tile);
                float dx = pos.X - cx, dy = pos.Y - cy;
                if (dx * dx + dy * dy < radius * radius) return true;
            }
        return false;
    }

    public Room RoomAt(int x, int y)
    {
        foreach (var r in Rooms) if (r.Contains(x, y)) return r;
        return null;
    }

    public Room RoomAtWorld(Vector2 p)
    {
        var c = WorldToCell(p);
        return RoomAt(c.X, c.Y);
    }
}

public static class DungeonGenerator
{
    public static DungeonMap Generate(int seed, int depth)
    {
        var rng = new Rng(seed * 31 + depth * 977 + 13);
        var map = new DungeonMap { W = 64, H = 64, BossFloor = depth % 3 == 0 };
        if (depth >= 2 && DataRegistry.Modifiers != null && DataRegistry.Modifiers.Count > 0)
            map.ModifierId = DataRegistry.Modifiers[rng.Next(DataRegistry.Modifiers.Count)].Id;
        map.Tiles = new byte[map.W, map.H];
        map.Explored = new bool[map.W, map.H];

        // ---- rooms ----
        var rooms = new List<Room>();
        int targetRooms = 9 + Math.Min(3, depth / 3);
        for (int attempt = 0; attempt < 400 && rooms.Count < targetRooms; attempt++)
        {
            int w = rng.Range(7, 12);
            int h = rng.Range(6, 10);
            int x = rng.Range(2, map.W - w - 3);
            int y = rng.Range(2, map.H - h - 3);
            var rect = new Rect2I(x - 2, y - 2, w + 4, h + 4);
            bool overlap = false;
            foreach (var r in rooms)
            {
                if (r.Rect.Intersects(rect)) { overlap = true; break; }
            }
            if (overlap) continue;
            rooms.Add(new Room { X = x, Y = y, W = w, H = h });
        }
        if (rooms.Count < 5) return Generate(seed + 7, depth);
        map.Rooms = rooms;

        // ---- pick start / stairs / boss ----
        Room start = rooms[0];
        foreach (var r in rooms)
            if (r.CX < start.CX || (r.CX == start.CX && r.CY < start.CY)) start = r;
        start.Kind = "start";
        map.StartCell = new Vector2I(start.CX, start.CY);
        map.AltarCell = new Vector2I(start.X + 1, start.Y + 1);
        // ---- campfire + NPC slots in the start room (avoid start / altar, spread across the room) ----
        Vector2I PickStartCell(int cx, int cy)
        {
            Vector2I fallback = new Vector2I(cx, cy);
            for (int radius = 0; radius <= 4; radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Abs(dx) != radius && Math.Abs(dy) != radius) continue;
                        int x = cx + dx, y = cy + dy;
                        if (x < start.X + 1 || y < start.Y + 1 || x >= start.X + start.W - 1 || y >= start.Y + start.H - 1) continue;
                        if (x == map.StartCell.X && y == map.StartCell.Y) continue;
                        if (x == map.AltarCell.Value.X && y == map.AltarCell.Value.Y) continue;
                        if (x == fallback.X && y == fallback.Y) continue;
                        return new Vector2I(x, y);
                    }
            }
            return fallback;
        }
        // campfire left-bottom, main NPC right-top, second NPC right-bottom (may be omitted by placement fallback)
        Vector2I camp = PickStartCell(start.X + 2, start.Y + start.H - 2);
        if (camp == map.StartCell || camp == map.AltarCell.Value) camp = new Vector2I(start.X + 1, start.Y + start.H - 2);
        map.CampfireCell = camp;
        Vector2I npc1 = PickStartCell(start.X + start.W - 2, start.Y + 2);
        if (npc1 != camp && npc1 != map.StartCell && npc1 != map.AltarCell.Value) map.NpcCell = npc1;
        Vector2I npc2 = PickStartCell(start.X + start.W - 2, start.Y + start.H - 2);
        if (npc2 != camp && npc2 != map.StartCell && npc2 != map.AltarCell.Value && (!map.NpcCell.HasValue || npc2 != map.NpcCell.Value)) map.NpcCell2 = npc2;

        Room far = null;
        float farD = -1;
        foreach (var r in rooms)
        {
            if (r == start) continue;
            float d = (r.CX - start.CX) * (r.CX - start.CX) + (r.CY - start.CY) * (r.CY - start.CY);
            if (d > farD) { farD = d; far = r; }
        }
        far.Kind = map.BossFloor ? "boss" : "stairs";
        map.StairsCell = new Vector2I(far.CX, far.CY + (map.BossFloor ? 2 : 0));
        if (map.BossFloor)
        {
            map.BossCell = new Vector2I(far.CX, far.CY - 2);
        }

        // treasure room
        var treasureCandidates = new List<Room>();
        foreach (var r in rooms) if (r != start && r != far) treasureCandidates.Add(r);
        if (treasureCandidates.Count > 0)
        {
            var tr = treasureCandidates[rng.Next(treasureCandidates.Count)];
            tr.Kind = "treasure";
            map.ChestCell = new Vector2I(tr.CX + rng.Range(-2, 2), tr.CY + rng.Range(-2, 2));
        }

        // ---- carve rooms ----
        foreach (var r in rooms)
            for (int y = r.Y; y < r.Y + r.H; y++)
                for (int x = r.X; x < r.X + r.W; x++)
                    map.Tiles[x, y] = 1;

        // ---- corridors: connect rooms sorted by x, then a few extra loops ----
        var ordered = new List<Room>(rooms);
        ordered.Sort((a, b) => a.CX != b.CX ? a.CX.CompareTo(b.CX) : a.CY.CompareTo(b.CY));
        for (int i = 0; i < ordered.Count - 1; i++)
            CarveCorridor(map, ordered[i].CX, ordered[i].CY, ordered[i + 1].CX, ordered[i + 1].CY, rng, 2);
        for (int k = 0; k < 2; k++)
        {
            var a = rooms[rng.Next(rooms.Count)];
            var b = rooms[rng.Next(rooms.Count)];
            if (a != b) CarveCorridor(map, a.CX, a.CY, b.CX, b.CY, rng, 2);
        }

        // ---- walls around floors ----
        for (int y = 0; y < map.H; y++)
        {
            for (int x = 0; x < map.W; x++)
            {
                if (map.Tiles[x, y] == 1) continue;
                bool near = false;
                for (int dy = -1; dy <= 1 && !near; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < map.W && ny < map.H && map.Tiles[nx, ny] == 1) { near = true; break; }
                    }
                if (near) map.Tiles[x, y] = 2;
            }
        }

        // ---- torches ----
        foreach (var r in rooms)
        {
            int count = r.W >= 10 ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                for (int tries = 0; tries < 20; tries++)
                {
                    int tx = r.X + rng.Range(1, r.W - 2);
                    int ty = r.Y + rng.Range(1, r.H - 2);
                    if (map.Tiles[tx, ty] != 1) continue;
                    if (tx == map.StairsCell.X && ty == map.StairsCell.Y) continue;
                    if (map.ChestCell.HasValue && map.ChestCell.Value.X == tx && map.ChestCell.Value.Y == ty) continue;
                    if (map.ShrineCell.HasValue && map.ShrineCell.Value.X == tx && map.ShrineCell.Value.Y == ty) continue;
                    if (map.AltarCell.HasValue && map.AltarCell.Value.X == tx && map.AltarCell.Value.Y == ty) continue;
                    if (map.CampfireCell.HasValue && map.CampfireCell.Value.X == tx && map.CampfireCell.Value.Y == ty) continue;
                    if (map.NpcCell.HasValue && map.NpcCell.Value.X == tx && map.NpcCell.Value.Y == ty) continue;
                    if (map.NpcCell2.HasValue && map.NpcCell2.Value.X == tx && map.NpcCell2.Value.Y == ty) continue;
                    if (map.BossCell.HasValue && map.BossCell.Value.X == tx && map.BossCell.Value.Y == ty) continue;
                    if (map.StartCell.X == tx && map.StartCell.Y == ty) continue;
                    bool dup = false;
                    foreach (var t in map.Torches) if (Math.Abs(t.X - tx) + Math.Abs(t.Y - ty) < 3) { dup = true; break; }
                    if (dup) continue;
                    map.Torches.Add(new Vector2I(tx, ty));
                    break;
                }
            }
        }

        // ---- optional shrine (floors 2+, 60% chance) in a random non-start, non-boss room ----
        if (depth >= 2 && rng.Chance(0.6f))
        {
            var shrineCands = new List<Room>();
            foreach (var r in rooms)
                if (r != start && r != far && r.Kind != "boss" && r.Kind != "treasure") shrineCands.Add(r);
            if (shrineCands.Count == 0)
                foreach (var r in rooms)
                    if (r != start && r != far && r.Kind != "boss") shrineCands.Add(r);
            if (shrineCands.Count > 0)
            {
                var sr = shrineCands[rng.Next(shrineCands.Count)];
                int sx = sr.CX + rng.Range(-1, 1), sy = sr.CY + rng.Range(-1, 1);
                if (map.IsFloor(sx, sy) && !(sx == map.ChestCell?.X && sy == map.ChestCell?.Y))
                    map.ShrineCell = new Vector2I(sx, sy);
            }
        }

        // ---- monster spawns ----
        var eligible = new List<MonsterDef>();
        foreach (var m in DataRegistry.Monsters.Values)
        {
            if (m.Boss) continue;
            if (m.MinDepth <= depth && m.Weight > 0) eligible.Add(m);
        }
        if (eligible.Count == 0) eligible.Add(DataRegistry.Monsters["skeleton"]);

        foreach (var r in rooms)
        {
            if (r.Kind == "start") continue;
            if (r.Kind == "boss")
            {
                map.Spawns.Add(new MonsterSpawn { Cell = map.BossCell.Value, MonsterId = PickBoss(depth), Elite = false });
                int adds = 2 + Math.Min(2, depth / 3);
                for (int i = 0; i < adds; i++)
                {
                    var cell = RandomCellInRoom(map, r, rng, 3);
                    map.Spawns.Add(new MonsterSpawn { Cell = cell, MonsterId = PickMonster(eligible, rng).Id, Elite = false });
                }
                continue;
            }
            int packSize = Math.Min(9, 3 + Math.Min(3, depth / 2) + rng.Next(2) + (depth > 18 ? 1 : 0));
            if (r.Kind == "treasure") packSize = Math.Max(2, packSize - 1);
            float eliteBonus = DataRegistry.Modifier(map.ModifierId)?.EliteBonus ?? 0f;
            bool hasElite = rng.Chance(EliteChance(depth) + eliteBonus);
            int eliteCount = depth > 21 && rng.Chance(Mathf.Min(0.35f, (depth - 21) * 0.025f)) ? 2 : 1;
            for (int i = 0; i < packSize; i++)
            {
                var cell = RandomCellInRoom(map, r, rng, 2);
                if (cell == map.StartCell) continue;
                map.Spawns.Add(new MonsterSpawn { Cell = cell, MonsterId = PickMonster(eligible, rng).Id, Elite = hasElite && i < eliteCount });
            }
        }

        // ---- vow stele + gather nodes (added content; drawn LAST so every pre-existing rng
        // draw above stays in the same order and a given seed keeps producing the exact same
        // layout across versions — old v8 saves keep their chests/shrines/spawns/boss gates) ----
        var spawnCells = new HashSet<Vector2I>();
        foreach (var sp in map.Spawns) spawnCells.Add(sp.Cell);

        // vow stele (depth 2+, 60% chance): click to start an elite-pack trial
        if (depth >= 2 && rng.Chance(0.6f))
        {
            var steleCands = new List<Room>();
            foreach (var r in rooms)
                if (r != start && r != far && r.Kind != "boss" && r.Kind != "treasure") steleCands.Add(r);
            if (steleCands.Count == 0)
                foreach (var r in rooms)
                    if (r != start && r != far && r.Kind != "boss") steleCands.Add(r);
            if (steleCands.Count > 0)
            {
                var sr = steleCands[rng.Next(steleCands.Count)];
                for (int tries = 0; tries < 8 && !map.SteleCell.HasValue; tries++)
                {
                    var cand = RandomCellInRoom(map, sr, rng, 2);
                    if (!map.IsFloor(cand.X, cand.Y) || map.RoomAt(cand.X, cand.Y) != sr) continue;
                    if (spawnCells.Contains(cand) || cand == map.StartCell) continue;
                    map.SteleCell = cand;
                }
            }
        }

        // gather nodes: one per region, two from depth 2 onward
        int gatherCount = depth >= 2 ? 2 : 1;
        for (int gi = 0; gi < gatherCount; gi++)
        {
            var gCands = new List<Room>();
            foreach (var r in rooms)
                if (r != start && r != far && r.Kind != "boss") gCands.Add(r);
            if (gCands.Count == 0) break;
            for (int tries = 0; tries < 16; tries++)
            {
                var gr = gCands[rng.Next(gCands.Count)];
                var gc = RandomCellInRoom(map, gr, rng, 2);
                if (gc == map.StartCell || !map.IsFloor(gc.X, gc.Y)) continue;
                if (spawnCells.Contains(gc)) continue;
                if (map.SteleCell.HasValue && map.SteleCell.Value == gc) continue;
                if (map.GatherSpots.Exists(s => s.Cell == gc)) continue;
                map.GatherSpots.Add(new GatherSpot { Cell = gc, Kind = rng.Next(3) });
                break;
            }
        }

        // ---- bounty champion + sealed vault: derived from an INDEPENDENT sub-rng so every
        // legacy/stele/gather draw above stays untouched (golden-hash / v8 save compatibility) ----
        if (depth >= 2)
        {
            var encounterRng = new Rng(seed * 733 + depth * 397 + 0x51ED);
            bool hasChampion = encounterRng.Chance(0.55f);
            bool hasVault = depth >= 3 && encounterRng.Chance(0.35f);
            if (hasVault) hasChampion = true; // a vault is always keyed by this region's champion
            bool FreeEncounterCell(Vector2I c)
            {
                if (!map.IsFloor(c.X, c.Y) || c == map.StartCell) return false;
                if (c == map.StairsCell || c == map.ChestCell || c == map.ShrineCell || c == map.BossCell
                    || c == map.AltarCell || c == map.CampfireCell || c == map.NpcCell || c == map.NpcCell2) return false;
                if (c == map.SteleCell || c == map.VaultCell || c == map.ChampionCell) return false;
                if (map.GatherSpots.Exists(g => g.Cell == c)) return false;
                if (spawnCells.Contains(c)) return false;
                if (map.Torches.Exists(t => t == c)) return false;
                return true;
            }
            var encRooms = new List<Room>();
            foreach (var r in rooms)
                if (r != start && r != far && r.Kind != "boss") encRooms.Add(r);
            if (hasChampion && encRooms.Count > 0)
            {
                var bounty = DataRegistry.PickBounty(depth, encounterRng);
                if (bounty != null)
                {
                    for (int tries = 0; tries < 12 && !map.ChampionCell.HasValue; tries++)
                    {
                        var room = encRooms[encounterRng.Next(encRooms.Count)];
                        var cand = RandomCellInRoom(map, room, encounterRng, 2);
                        if (!FreeEncounterCell(cand)) continue;
                        map.ChampionCell = cand;
                        map.ChampionBountyId = bounty.Id;
                    }
                    if (!map.ChampionCell.HasValue) map.ChampionBountyId = "";
                }
            }
            if (hasVault && map.ChampionCell.HasValue)
            {
                Room vaultRoom = null;
                foreach (var r in encRooms) if (r.Kind == "treasure") { vaultRoom = r; break; }
                for (int tries = 0; tries < 12 && !map.VaultCell.HasValue; tries++)
                {
                    var room = vaultRoom ?? encRooms[encounterRng.Next(encRooms.Count)];
                    var cand = RandomCellInRoom(map, room, encounterRng, 2);
                    if (!FreeEncounterCell(cand)) continue;
                    map.VaultCell = cand;
                }
            }
        }
        return map;
    }

    /// <summary>Elite pack chance by floor; ramps faster once the endless loop begins (>15).</summary>
    public static float EliteChance(int depth) =>
        Mathf.Clamp(0.16f + Mathf.Min(0.15f, depth * 0.02f) + Mathf.Min(0.25f, Mathf.Max(0, depth - 15) * 0.015f), 0f, 0.65f);

    /// <summary>
    /// Selects the boss for a boss floor: depth 3/15/... = Warden (classic), depth 6/12/... = Butcher,
    /// depth 9/18/... = Overlord; from depth 21 onward the endless sovereigns rotate
    /// (21/30/... Ash Sovereign, 24/33/... Frost Sovereign, 27/36/... Void Herald).
    /// </summary>
    public static string PickBoss(int depth)
    {
        string id;
        if (depth >= 21 && depth % 3 == 0)
            id = (depth / 3 - 7) % 3 == 0 ? "ash_sovereign" : (depth / 3 - 7) % 3 == 1 ? "frost_sovereign" : "void_herald";
        else if (depth % 9 == 0) id = "overlord";
        else if (depth % 6 == 0) id = "butcher";
        else id = "warden";
        return DataRegistry.Monsters.ContainsKey(id) ? id : "warden";
    }

    private static MonsterDef PickMonster(List<MonsterDef> eligible, Rng rng)
    {
        var ws = new List<float>();
        foreach (var m in eligible) ws.Add(m.Weight);
        return eligible[rng.Weighted(ws)];
    }

    private static Vector2I RandomCellInRoom(DungeonMap map, Room r, Rng rng, int margin)
    {
        for (int tries = 0; tries < 30; tries++)
        {
            int x = rng.Range(r.X + 1, r.X + r.W - 2);
            int y = rng.Range(r.Y + 1, r.Y + r.H - 2);
            if (map.Tiles[x, y] != 1) continue;
            if (x == map.StairsCell.X && y == map.StairsCell.Y) continue;
            if (map.BossCell.HasValue && map.BossCell.Value.X == x && map.BossCell.Value.Y == y) continue;
            if (map.ChestCell.HasValue && map.ChestCell.Value.X == x && map.ChestCell.Value.Y == y) continue;
            if (map.ShrineCell.HasValue && map.ShrineCell.Value.X == x && map.ShrineCell.Value.Y == y) continue;
            if (map.SteleCell.HasValue && map.SteleCell.Value.X == x && map.SteleCell.Value.Y == y) continue;
            if (map.GatherSpots.Exists(g => g.Cell.X == x && g.Cell.Y == y)) continue;
            if (map.AltarCell.HasValue && map.AltarCell.Value.X == x && map.AltarCell.Value.Y == y) continue;
            if (map.CampfireCell.HasValue && map.CampfireCell.Value.X == x && map.CampfireCell.Value.Y == y) continue;
            if (map.NpcCell.HasValue && map.NpcCell.Value.X == x && map.NpcCell.Value.Y == y) continue;
            if (map.NpcCell2.HasValue && map.NpcCell2.Value.X == x && map.NpcCell2.Value.Y == y) continue;
            bool onTorch = false;
            foreach (var t in map.Torches) if (t.X == x && t.Y == y) { onTorch = true; break; }
            if (onTorch) continue;
            return new Vector2I(x, y);
        }
        return new Vector2I(r.CX, r.CY);
    }

    private static void CarveCorridor(DungeonMap map, int x0, int y0, int x1, int y1, Rng rng, int width)
    {
        bool horizFirst = rng.Chance(0.5f);
        if (horizFirst)
        {
            CarveH(map, x0, x1, y0, width);
            CarveV(map, y0, y1, x1, width);
        }
        else
        {
            CarveV(map, y0, y1, x0, width);
            CarveH(map, x0, x1, y1, width);
        }
    }

    private static void CarveH(DungeonMap map, int x0, int x1, int y, int width)
    {
        int a = Math.Min(x0, x1), b = Math.Max(x0, x1);
        for (int x = a; x <= b; x++)
            for (int k = 0; k < width; k++)
                if (map.InBounds(x, y + k)) map.Tiles[x, y + k] = 1;
    }

    private static void CarveV(DungeonMap map, int y0, int y1, int x, int width)
    {
        int a = Math.Min(y0, y1), b = Math.Max(y0, y1);
        for (int y = a; y <= b; y++)
            for (int k = 0; k < width; k++)
                if (map.InBounds(x + k, y)) map.Tiles[x + k, y] = 1;
    }
}
