using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>One dungeon floor: builds tiles, spawns entities, handles camera, input, fx and combat queries.</summary>
public partial class Level : Node2D
{
    public const int Tile = 32;

    public int Depth = 1;
    public int Seed = 1;
    public bool IsBossFloor;
    public DungeonMap Map;
    public Rng Rng;
    public Player Player;
    public Enemy Boss;
    public Stairs Stairs;
    public Altar Altar;
    public Campfire Campfire;
    public Shrine Shrine;
    public string ModifierId = "";
    public FloorModifierDef Modifier => DataRegistry.Modifier(ModifierId);
    public bool BossRushMode;
    public int RushWave;
    public string RushBossId = "";
    public readonly List<Npc> Npcs = new();
    public bool BossDefeated;
    public readonly List<Enemy> Enemies = new();
    public readonly List<Projectile> Projectiles = new();
    public readonly List<Pickup> Pickups = new();
    public readonly List<Summon> Summons = new();
    public readonly List<GroundZone> Zones = new();
    public readonly List<Chest> Chests = new();
    public readonly List<Torch> Torches = new();

    public bool BossLock => IsBossFloor && Boss != null && IsInstanceValid(Boss) && !Boss.Dead;

    private TileMapLayer _floorLayer, _wallLayer, _decorLayer;
    private Node2D _entities, _fxLayer;
    private DrawNode _particleNode, _textNode;
    private Camera2D _camera;
    private AStarGrid2D _astar;

    private Vector2 _camPos;
    private float _shakeTime, _shakeAmp;

    private struct Particle { public Vector2 Pos, Vel; public float Life, MaxLife, Size, Gravity, Drag; public Color Color; }
    private readonly List<Particle> _particles = new();

    private class FloatText { public Vector2 Pos; public string Text; public Color Color; public float Life, MaxLife, Vy, Drift, Age; public int Size; }
    private readonly List<FloatText> _texts = new();

    private bool _holdMove;
    private float _holdTimer;
    private Vector2 _lastHoldPos;
    private float _exploreTimer;
    private float _sfxClock;
    private readonly Dictionary<string, float> _sfxLast = new();

    public void PlaySfxThrottled(string name, float volDb = -8f, float minInterval = 0.05f)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (_sfxLast.TryGetValue(name, out float t) && _sfxClock - t < minInterval) return;
        _sfxLast[name] = _sfxClock;
        AudioManager.I?.PlaySfx(name, volDb, 0.12f);
    }

    // ------------------------------------------------------------------ setup

    public override void _Ready()
    {
        Rng = new Rng(Seed * 7 + Depth * 131 + 5);
        int genDepth = BossRushMode ? 3 : Depth; // boss rush always uses a boss-arena layout
        Map = DungeonGenerator.Generate(Seed, genDepth);
        IsBossFloor = Map.BossFloor;
        if (BossRushMode)
        {
            RushBossId = Game.RushBossForWave(RushWave);
            Map.AltarCell = null; Map.CampfireCell = null; Map.NpcCell = null; Map.NpcCell2 = null;
            Map.ChestCell = null; Map.ShrineCell = null; Map.ModifierId = "";
            Vector2I bossCell = Map.BossCell ?? Map.StartCell;
            Map.Spawns = new List<MonsterSpawn> { new MonsterSpawn { Cell = bossCell, MonsterId = RushBossId, Elite = false } };
        }
        ModifierId = Map.ModifierId ?? "";

        BuildTiles();
        BuildAStar();
        _entities = new Node2D { Name = "Entities", YSortEnabled = true };
        AddChild(_entities);
        _fxLayer = new Node2D { Name = "Fx", ZIndex = 10 };
        AddChild(_fxLayer);
        _particleNode = new DrawNode { Name = "Particles", ZIndex = 20, OnDraw = DrawParticles };
        AddChild(_particleNode);
        _textNode = new DrawNode { Name = "Texts", ZIndex = 60, OnDraw = DrawTexts };
        AddChild(_textNode);

        SpawnEntities();
        SetupCamera();

        var modulate = new CanvasModulate { Color = new Color(0.43f, 0.41f, 0.56f) };
        AddChild(modulate);

        Game.I.Ui?.Hud?.Bind(this);
    }

    private static int Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (int)(h & 0x7fffffff);
        }
    }

    private static TileSet MakeTileSet(string texPath, int cols, int rows)
    {
        // native 2x tile atlas (64px cells); layers are drawn at half logical scale (see BuildTiles)
        int cell = Tile * 2;
        var ts = new TileSet { TileSize = new Vector2I(cell, cell) };
        var src = new TileSetAtlasSource
        {
            Texture = UiKit.Tex(texPath),
            TextureRegionSize = new Vector2I(cell, cell),
        };
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
                src.CreateTile(new Vector2I(x, y));
        ts.AddSource(src, 0);
        return ts;
    }

    private void BuildTiles()
    {
        _floorLayer = new TileMapLayer { Name = "Floor", TileSet = MakeTileSet("tiles/floor.png", 4, 2), ZIndex = -20, Scale = Vector2.One * 0.5f };
        AddChild(_floorLayer);
        _decorLayer = new TileMapLayer { Name = "Decor", TileSet = MakeTileSet("tiles/decor.png", 4, 1), ZIndex = -18, Scale = Vector2.One * 0.5f };
        AddChild(_decorLayer);
        _wallLayer = new TileMapLayer { Name = "Wall", TileSet = MakeTileSet("tiles/wall.png", 4, 4), ZIndex = -10, Scale = Vector2.One * 0.5f };
        AddChild(_wallLayer);

        for (int y = 0; y < Map.H; y++)
        {
            for (int x = 0; x < Map.W; x++)
            {
                byte t = Map.Tiles[x, y];
                var cell = new Vector2I(x, y);
                if (t == 1)
                {
                    int v = Hash(x, y, Seed) % 8;
                    _floorLayer.SetCell(cell, 0, new Vector2I(v % 4, v / 4));
                    if (Hash(x, y, Seed + 77) % 100 < 11)
                    {
                        int dv = Hash(x, y, Seed + 31) % 4;
                        _decorLayer.SetCell(cell, 0, new Vector2I(dv, 0));
                    }
                }
                else if (t == 2)
                {
                    int mask = (Map.IsWall(x, y - 1) ? 1 : 0) | (Map.IsWall(x + 1, y) ? 2 : 0) |
                               (Map.IsWall(x, y + 1) ? 4 : 0) | (Map.IsWall(x - 1, y) ? 8 : 0);
                    _wallLayer.SetCell(cell, 0, new Vector2I(mask % 4, mask / 4));
                }
            }
        }
    }

    private void BuildAStar()
    {
        _astar = new AStarGrid2D
        {
            Region = new Rect2I(0, 0, Map.W, Map.H),
            CellSize = Vector2.One,
            Offset = Vector2.Zero,
            DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles,
            DefaultComputeHeuristic = AStarGrid2D.Heuristic.Octile,
        };
        _astar.Update();
        for (int y = 0; y < Map.H; y++)
            for (int x = 0; x < Map.W; x++)
                if (Map.Tiles[x, y] != 1) _astar.SetPointSolid(new Vector2I(x, y), true);
    }

    private void SpawnEntities()
    {
        Player = new Player { Level = this, Position = Map.CellCenter(Map.StartCell), Name = "Player" };
        _entities.AddChild(Player);

        if (!BossRushMode)
        {
            Stairs = new Stairs { Level = this, Position = Map.CellCenter(Map.StairsCell), Name = "Stairs" };
            _entities.AddChild(Stairs);
        }

        if (Map.AltarCell.HasValue)
        {
            Altar = new Altar { Level = this, Position = Map.CellCenter(Map.AltarCell.Value), Name = "Altar" };
            _entities.AddChild(Altar);
        }

        // ---- story hub: campfire + up to 2 NPCs in the start room ----
        if (Map.CampfireCell.HasValue)
        {
            Campfire = new Campfire { Level = this, Position = Map.CellCenter(Map.CampfireCell.Value), Name = "Campfire" };
            _entities.AddChild(Campfire);
        }
        var npcIds = Story.NpcsForFloor(Depth, Game.I?.Data?.ClassId ?? "warrior", Seed);
        var npcCells = new List<Vector2I>();
        if (Map.NpcCell.HasValue) npcCells.Add(Map.NpcCell.Value);
        if (Map.NpcCell2.HasValue) npcCells.Add(Map.NpcCell2.Value);
        for (int i = 0; i < npcIds.Count && i < npcCells.Count; i++)
        {
            var ndef = DataRegistry.Npc(npcIds[i]);
            if (ndef == null) continue;
            var npc = new Npc { Level = this, Def = ndef, Position = Map.CellCenter(npcCells[i]), Name = "Npc_" + ndef.Id };
            _entities.AddChild(npc);
            Npcs.Add(npc);
        }

        if (Map.ChestCell.HasValue)
        {
            var chest = new Chest { Level = this, Position = Map.CellCenter(Map.ChestCell.Value), LootIlvl = Depth + 1, Name = "Chest" };
            _entities.AddChild(chest);
            Chests.Add(chest);
        }
        if (Map.ShrineCell.HasValue)
        {
            Shrine = new Shrine { Level = this, Position = Map.CellCenter(Map.ShrineCell.Value), Name = "Shrine" };
            _entities.AddChild(Shrine);
        }

        foreach (var tc in Map.Torches)
        {
            var torch = new Torch { Level = this, Position = Map.CellCenter(tc), Name = "Torch" };
            _entities.AddChild(torch);
            Torches.Add(torch);
        }

        foreach (var sp in Map.Spawns)
        {
            var def = DataRegistry.Monsters[sp.MonsterId];
            Vector2 pos = Map.CellCenter(sp.Cell);
            if (!def.Boss) pos += new Vector2(Rng.Range(-7f, 7f), Rng.Range(-5f, 5f));
            if (Map.IsBlockedAt(pos, 8)) pos = Map.CellCenter(sp.Cell);
            var e = new Enemy { Level = this, Position = pos, Name = "Enemy_" + sp.MonsterId };
            e.Init(def, Depth, sp.Elite, Rng);
            _entities.AddChild(e);
            Enemies.Add(e);
            if (def.Boss) Boss = e;
        }
    }

    private void SetupCamera()
    {
        _camera = new Camera2D
        {
            Name = "Camera",
            PositionSmoothingEnabled = false,
            LimitLeft = 0,
            LimitTop = 0,
            LimitRight = Map.W * Tile,
            LimitBottom = Map.H * Tile,
            Enabled = true,
        };
        AddChild(_camera);
        _camera.MakeCurrent();
        _camPos = Player.Position;
        _camera.Position = _camPos.Round();
    }

    // ------------------------------------------------------------------ frame update

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Game.I.InGame) Game.I.Data.PlayTime += dt;
        _sfxClock += dt;

        UpdateCamera(dt);
        UpdateParticles(dt);
        UpdateTexts(dt);
        UpdateSeparation();

        _exploreTimer -= dt;
        if (_exploreTimer <= 0)
        {
            _exploreTimer = 0.15f;
            MarkExplored(Player.Position, 6);
        }

        // hold-to-move
        if (_holdMove)
        {
            if (!Input.IsMouseButtonPressed(MouseButton.Left) || Game.I.Ui.IsModalOpen || Player == null || Player.Dead)
            {
                _holdMove = false;
            }
            else
            {
                _holdTimer -= dt;
                Vector2 wp = GetGlobalMousePosition();
                if (_holdTimer <= 0 && wp.DistanceTo(_lastHoldPos) > 26f && wp.DistanceTo(Player.Position) > 34f)
                {
                    _holdTimer = 0.14f;
                    _lastHoldPos = wp;
                    if (Player.AttackTarget == null && Player.Interact == null) Player.MoveTo(wp);
                }
            }
        }

        Enemies.RemoveAll(e => !IsInstanceValid(e));
        Projectiles.RemoveAll(p => !IsInstanceValid(p));
        Pickups.RemoveAll(p => !IsInstanceValid(p));
        Summons.RemoveAll(sm => !IsInstanceValid(sm));
        Npcs.RemoveAll(n => !IsInstanceValid(n));
        Zones.RemoveAll(z => !IsInstanceValid(z));
        Chests.RemoveAll(c => !IsInstanceValid(c));
        Torches.RemoveAll(t => !IsInstanceValid(t));
    }

    private void UpdateSeparation()
    {
        for (int i = 0; i < Enemies.Count; i++)
        {
            var a = Enemies[i];
            if (!IsInstanceValid(a) || a.Dead) continue;
            for (int j = i + 1; j < Enemies.Count; j++)
            {
                var b = Enemies[j];
                if (!IsInstanceValid(b) || b.Dead) continue;
                Vector2 d = b.Position - a.Position;
                float minD = a.Radius + b.Radius - 3f;
                float dist = d.Length();
                if (dist >= minD || dist < 0.001f) continue;
                Vector2 push = d / dist * ((minD - dist) * 0.5f);
                if (!Map.IsBlockedAt(a.Position - push, a.Radius * 0.7f)) a.Position -= push;
                if (!Map.IsBlockedAt(b.Position + push, b.Radius * 0.7f)) b.Position += push;
            }
        }
    }

    private void UpdateCamera(float dt)
    {
        if (Player == null || !IsInstanceValid(Player)) return;
        Vector2 target = Player.Position + new Vector2(0, -12);
        if (IsInstanceValid(Player) && !Player.Dead)
        {
            Vector2 mouse = GetGlobalMousePosition();
            target += (mouse - Player.Position).LimitLength(90f) * 0.12f;
        }
        _camPos = _camPos.Lerp(target, 1f - Mathf.Exp(-9f * dt));
        Vector2 pos = _camPos.Round();
        if (_shakeTime > 0)
        {
            _shakeTime -= dt;
            float k = _shakeAmp * Mathf.Clamp(_shakeTime / 0.25f, 0f, 1f);
            pos += new Vector2(Rng.Range(-k, k), Rng.Range(-k, k)).Round();
        }
        _camera.Position = pos;
    }

    private void MarkExplored(Vector2 pos, int radius)
    {
        var c = Map.WorldToCell(pos);
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                int x = c.X + dx, y = c.Y + dy;
                if (Map.InBounds(x, y) && dx * dx + dy * dy <= radius * radius) Map.Explored[x, y] = true;
            }
    }

    // ------------------------------------------------------------------ particles & texts

    public void SpawnParticles(Vector2 pos, int count, Color color, float speedMin, float speedMax, float life = 0.5f, float size = 2f, float gravity = 220f, Vector2? dir = null, float spreadRad = Mathf.Pi * 2f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = dir.HasValue ? dir.Value.Angle() + Rng.Range(-spreadRad * 0.5f, spreadRad * 0.5f) : Rng.Range(0f, Mathf.Tau);
            float sp = Rng.Range(speedMin, speedMax);
            var p = new Particle
            {
                Pos = pos + new Vector2(Rng.Range(-3f, 3f), Rng.Range(-3f, 3f)),
                Vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp,
                Life = life * Rng.Range(0.6f, 1.2f),
                MaxLife = life,
                Size = size * Rng.Range(0.7f, 1.3f),
                Gravity = gravity,
                Drag = 1.5f,
                Color = color,
            };
            _particles.Add(p);
        }
    }

    private void UpdateParticles(float dt)
    {
        if (_particles.Count == 0) return;
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Vel = new Vector2(p.Vel.X, p.Vel.Y + p.Gravity * dt) * Mathf.Max(0f, 1f - p.Drag * dt);
            p.Pos += p.Vel * dt;
            _particles[i] = p;
        }
        _particleNode.QueueRedraw();
    }

    private void DrawParticles(DrawNode d)
    {
        foreach (var p in _particles)
        {
            float a = Mathf.Clamp(p.Life / p.MaxLife, 0f, 1f);
            var c = new Color(p.Color.R, p.Color.G, p.Color.B, p.Color.A * Mathf.Min(1f, a * 2.5f));
            d.DrawRect(new Rect2(p.Pos.Round(), new Vector2(p.Size, p.Size)), c);
        }
    }

    public void FloatingText(Vector2 pos, string text, Color color, int size = 12, bool crit = false)
    {
        _texts.Add(new FloatText
        {
            Pos = pos + new Vector2(Rng.Range(-5f, 5f), Rng.Range(-4f, 2f)),
            Text = text,
            Color = color,
            Life = crit ? 1.15f : 0.85f,
            MaxLife = crit ? 1.15f : 0.85f,
            Size = crit ? 24 : size,
            Vy = crit ? -46f : -36f,
            Drift = Rng.Range(-8f, 8f),
            Age = 0f,
        });
    }

    private void UpdateTexts(float dt)
    {
        if (_texts.Count == 0) return;
        for (int i = _texts.Count - 1; i >= 0; i--)
        {
            var t = _texts[i];
            t.Life -= dt;
            t.Age += dt;
            if (t.Life <= 0)
            {
                _texts.RemoveAt(i);
                continue;
            }
            t.Pos += new Vector2(t.Drift * dt, t.Vy * dt);
            t.Vy *= Mathf.Max(0f, 1f - 2.2f * dt);
            _texts[i] = t;
        }
        _textNode.QueueRedraw();
    }

    private void DrawTexts(DrawNode d)
    {
        foreach (var t in _texts)
        {
            float a = Mathf.Clamp(t.Life / t.MaxLife * 2f, 0f, 1f);
            var c = new Color(t.Color.R, t.Color.G, t.Color.B, a);
            // brief pop-in scale for punchy damage/crit feedback
            float pop = t.Age < 0.11f ? 1.0f + 0.38f * (1f - t.Age / 0.11f) : 1f;
            int sz = Mathf.Max(8, Mathf.RoundToInt(t.Size * pop));
            UiKit.DrawText(d, t.Text, t.Pos.X, t.Pos.Y, c, sz, outline: true, align: 1);
        }
    }

    // ------------------------------------------------------------------ fx helpers

    public AnimFx SpawnFx(string texPath, Vector2 pos, int cols, int frames, float fps, float rotation = 0f, float scale = 1f, Color? modulate = null, bool loop = false, float delay = 0f, float fadeOut = 0f, float endScale = 0f, int zIndex = 0)
    {
        var fx = new AnimFx
        {
            Texture = UiKit.Tex(texPath),
            Cols = cols,
            Frames = frames,
            Fps = fps,
            Position = pos,
            Rotation = rotation,
            Scale = Vector2.One * scale,
            Modulate = modulate ?? Colors.White,
            Loop = loop,
            Delay = delay,
            FadeOut = fadeOut,
            StartScale = scale,
            EndScale = endScale <= 0f ? scale : endScale,
            ZIndex = zIndex,
        };
        _fxLayer.AddChild(fx);
        return fx;
    }

    /// <summary>
    /// Element-flavoured expanding AoE burst: 6-frame sheet sized to radius, a soft tinted glow
    /// underneath and a few flying sparks. Replaces the old flat single-frame ring for novas,
    /// ground blasts, shouts, boss slams and triggered specials.
    /// </summary>
    public AnimFx SpawnNovaFx(DamageType type, Vector2 pos, float radius)
    {
        Color col = Combat.TypeColor(type);
        float scale = Mathf.Clamp(radius / 84f, 0.25f, 1.7f);
        var fx = SpawnFx(Combat.NovaFx(type), pos, 6, 6, 18f, 0f, scale, Colors.White, zIndex: 1);
        var glowCol = new Color(col.R, col.G, col.B, 0.32f);
        SpawnFx("fx/glow.png", pos, 1, 1, 1f, 0f, Mathf.Max(0.7f, radius / 30f), glowCol,
            loop: true, fadeOut: 0.3f, endScale: Mathf.Max(1.1f, radius / 17f), zIndex: 0);
        SpawnParticles(pos, 12, col, 40f, 140f, 0.42f, 2f, 40f);
        return fx;
    }

    public void Shake(float amp, float time = 0.25f)
    {
        _shakeAmp = Mathf.Max(_shakeAmp, amp);
        _shakeTime = Mathf.Max(_shakeTime, time);
    }

    public void Blood(Vector2 pos, Color color, int count = 8)
    {
        SpawnParticles(pos, count, color, 30f, 120f, 0.45f, 2f, 260f);
    }

    public void Embers(Vector2 pos, int count = 1)
    {
        SpawnParticles(pos, count, new Color("#ffb040"), 8f, 26f, 1.2f, 1.5f, -18f, Vector2.Up, 1.2f);
    }

    // ------------------------------------------------------------------ queries & pathfinding

    public Vector2I ClampCell(Vector2I c) => new(Math.Clamp(c.X, 0, Map.W - 1), Math.Clamp(c.Y, 0, Map.H - 1));

    public Vector2I? NearestFloorCell(Vector2I c, int maxR)
    {
        if (Map.IsFloor(c.X, c.Y)) return c;
        for (int r = 1; r <= maxR; r++)
        {
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                    int x = c.X + dx, y = c.Y + dy;
                    if (Map.IsFloor(x, y)) return new Vector2I(x, y);
                }
        }
        return null;
    }

    public bool HasLineOfSight(Vector2 a, Vector2 b, float radius)
    {
        float dist = a.DistanceTo(b);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / 6f));
        for (int i = 1; i < steps; i++)
        {
            Vector2 p = a.Lerp(b, i / (float)steps);
            if (Map.IsBlockedAt(p, radius)) return false;
        }
        return true;
    }

    /// <summary>World-space path (excluding start), smoothed with line-of-sight.</summary>
    public List<Vector2> FindPath(Vector2 from, Vector2 to, float radius)
    {
        var result = new List<Vector2>();
        var fc = ClampCell(Map.WorldToCell(from));
        var tc = ClampCell(Map.WorldToCell(to));
        if (!Map.IsFloor(tc.X, tc.Y))
        {
            var alt = NearestFloorCell(tc, 6);
            if (alt == null) return result;
            tc = alt.Value;
            to = Map.CellCenter(tc);
        }
        if (!Map.IsFloor(fc.X, fc.Y)) fc = Map.StartCell;
        var cells = _astar.GetIdPath(fc, tc, true);
        if (cells == null || cells.Count == 0)
        {
            if (HasLineOfSight(from, to, radius * 0.8f)) result.Add(to);
            return result;
        }
        var pts = new List<Vector2>();
        for (int i = 1; i < cells.Count; i++) pts.Add(Map.CellCenter(cells[i]));
        if (pts.Count == 0) return result;
        if (Map.WorldToCell(to) == tc) pts[pts.Count - 1] = to;

        Vector2 cur = from;
        int idx = 0;
        int guard = 0;
        while (idx < pts.Count && guard++ < 256)
        {
            int far = idx;
            for (int j = pts.Count - 1; j > idx; j--)
            {
                if (HasLineOfSight(cur, pts[j], radius * 0.8f))
                {
                    far = j;
                    break;
                }
            }
            result.Add(pts[far]);
            cur = pts[far];
            idx = far + 1;
        }
        return result;
    }

    public Enemy GetEnemyAt(Vector2 worldPos)
    {
        Enemy best = null;
        float bestD = float.MaxValue;
        foreach (var e in Enemies)
        {
            if (!IsInstanceValid(e) || e.Dead) continue;
            float d = (e.Position + new Vector2(0, -10f * e.Def.Size)).DistanceTo(worldPos);
            if (d < e.Radius + 11f && d < bestD)
            {
                best = e;
                bestD = d;
            }
        }
        return best;
    }

    public Pickup GetPickupAt(Vector2 worldPos)
    {
        Pickup best = null;
        float bestD = float.MaxValue;
        foreach (var p in Pickups)
        {
            if (!IsInstanceValid(p)) continue;
            float d = (p.Position + new Vector2(0, -8)).DistanceTo(worldPos);
            if (d < 16f && d < bestD)
            {
                best = p;
                bestD = d;
            }
        }
        return best;
    }

    public Chest GetChestAt(Vector2 worldPos)
    {
        foreach (var c in Chests)
        {
            if (!IsInstanceValid(c)) continue;
            if ((c.Position + new Vector2(0, -8)).DistanceTo(worldPos) < 20f) return c;
        }
        return null;
    }

    public Npc GetNpcAt(Vector2 worldPos)
    {
        Npc best = null;
        float bestD = float.MaxValue;
        foreach (var n in Npcs)
        {
            if (!IsInstanceValid(n) || n.Def == null) continue;
            float d = (n.Position + new Vector2(0, -8)).DistanceTo(worldPos);
            if (d < 22f && d < bestD) { best = n; bestD = d; }
        }
        return best;
    }

    public Enemy GetNearestEnemy(Vector2 pos, float maxDist, Enemy exclude = null)
    {
        Enemy best = null;
        float bestD = maxDist;
        foreach (var e in Enemies)
        {
            if (!IsInstanceValid(e) || e.Dead || e == exclude) continue;
            float d = e.Position.DistanceTo(pos);
            if (d < bestD)
            {
                best = e;
                bestD = d;
            }
        }
        return best;
    }

    public List<Enemy> EnemiesInRadius(Vector2 center, float radius, Enemy exclude = null)
    {
        var list = new List<Enemy>();
        foreach (var e in Enemies)
        {
            if (!IsInstanceValid(e) || e.Dead || e == exclude) continue;
            if (e.Position.DistanceTo(center) - e.Radius <= radius) list.Add(e);
        }
        return list;
    }

    public List<Enemy> EnemiesInArc(Vector2 center, Vector2 dir, float range, float arcDeg, Enemy exclude = null)
    {
        var list = new List<Enemy>();
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector2.Right;
        float cosHalf = Mathf.Cos(Mathf.DegToRad(arcDeg * 0.5f));
        foreach (var e in Enemies)
        {
            if (!IsInstanceValid(e) || e.Dead || e == exclude) continue;
            Vector2 to = e.Position - center;
            float d = to.Length();
            if (d - e.Radius > range) continue;
            if (d > 8f && to.Normalized().Dot(dir) < cosHalf) continue;
            list.Add(e);
        }
        return list;
    }

    // ------------------------------------------------------------------ spawning

    public Enemy SpawnEnemy(string monsterId, Vector2 pos, bool elite = false)
    {
        var def = DataRegistry.Monsters[monsterId];
        var e = new Enemy { Level = this, Position = pos, Name = "Enemy_" + monsterId };
        e.Init(def, Depth, elite, Rng);
        _entities.AddChild(e);
        Enemies.Add(e);
        return e;
    }

    public Projectile SpawnProjectile(Vector2 pos, Vector2 vel, bool fromPlayer, float damage, DamageType type, bool crit, float explodeRadius, float hitRadius, string sprite, int cols, int frames, float fps, float life = 3f)
    {
        var p = new Projectile
        {
            Level = this,
            Position = pos,
            Velocity = vel,
            FromPlayer = fromPlayer,
            Damage = damage,
            Type = type,
            Crit = crit,
            ExplodeRadius = explodeRadius,
            HitRadius = hitRadius,
            SpritePath = sprite,
            Cols = cols,
            Frames = frames,
            Fps = fps,
            Life = life,
            Name = "Projectile",
        };
        _entities.AddChild(p);
        Projectiles.Add(p);
        return p;
    }

    public Summon SpawnSummon(Player owner, SkillDef def, float damage, DamageType type, float penetration)
    {
        foreach (var old in Summons)
            if (IsInstanceValid(old) && old.SkillId == def.Id) old.QueueFree();
        Vector2 pos = owner.Position + owner.Facing * 26f;
        if (Map.IsBlockedAt(pos, 9f)) pos = owner.Position;
        var sm = new Summon
        {
            Level = this,
            Caster = owner,
            Kind = string.IsNullOrEmpty(def.SummonKind) ? "turret" : def.SummonKind,
            SkillId = def.Id,
            Damage = damage,
            Type = type,
            Penetration = penetration,
            AttackInterval = def.Tick > 0f ? def.Tick : 0.8f,
            Range = def.Range > 0f ? def.Range : 240f,
            Speed = def.Speed > 0f ? def.Speed : 110f,
            Life = def.Duration > 0f ? def.Duration : 15f,
            ProjectileSprite = Combat.ShotFx(type),
            Position = pos,
            Name = "Summon_" + def.Id,
        };
        _entities.AddChild(sm);
        Summons.Add(sm);
        return sm;
    }

    public GroundZone SpawnGroundZone(Player owner, Vector2 pos, float radius, float duration, float tick, float tickDamage, float burstDamage, DamageType type, float penetration, bool burst, float delay)
    {
        var z = new GroundZone
        {
            Level = this,
            Caster = owner,
            Position = pos,
            Radius = radius,
            Duration = duration,
            TickInterval = tick,
            Damage = tickDamage,
            BurstDamage = burstDamage,
            Type = type,
            Penetration = penetration,
            Burst = burst,
            Delay = delay,
            Name = "GroundZone",
        };
        AddChild(z);
        Zones.Add(z);
        return z;
    }

    private Vector2 Scatter(Vector2 pos)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = Rng.Range(0f, Mathf.Tau);
            float r = Rng.Range(14f, 34f);
            Vector2 p = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            if (!Map.IsBlockedAt(p, 9f)) return p;
        }
        return pos;
    }

    public Pickup DropItem(Vector2 pos, ItemInstance item)
    {
        var p = new Pickup { Level = this, Position = Scatter(pos), Type = Pickup.Kind.Item, Item = item, Name = "Pickup" };
        _entities.AddChild(p);
        Pickups.Add(p);
        return p;
    }

    public Pickup DropGold(Vector2 pos, int amount)
    {
        var p = new Pickup { Level = this, Position = Scatter(pos), Type = Pickup.Kind.Gold, GoldAmount = amount, Name = "Pickup" };
        _entities.AddChild(p);
        Pickups.Add(p);
        return p;
    }

    public Pickup DropPotion(Vector2 pos)
    {
        var p = new Pickup { Level = this, Position = Scatter(pos), Type = Pickup.Kind.Potion, Name = "Pickup" };
        _entities.AddChild(p);
        Pickups.Add(p);
        return p;
    }

    public void DropGem(Vector2 pos)
    {
        var gems = DataRegistry.GemList;
        if (gems == null || gems.Count == 0) return;
        var ws = new List<float>();
        foreach (var g in gems) ws.Add(g.Weight <= 0f ? 1f : g.Weight);
        var gem = gems[Rng.Weighted(ws)];
        var data = Game.I.Data;
        data.Gems[gem.Id] = (data.Gems.TryGetValue(gem.Id, out int c) ? c : 0) + 1;
        Codex.OnGemObtained(gem.Id);
        DropStats.OnGemObtained(gem.Id);
        Game.I.Notify($"获得 {gem.Name}（宝石/符文）", Color.FromHtml(string.IsNullOrEmpty(gem.Color) ? "#ffffff" : gem.Color));
    }

    public void DropLoot(Vector2 pos, int ilvl, float magicFind, bool boss, bool elite, float goldFind = 0f, float potionFind = 0f)
    {
        if (boss || Rng.Chance(0.72f))
        {
            int amount = Rng.Range(3, 8) * Math.Max(1, ilvl) * (boss ? 14 : elite ? 4 : 1) + (boss ? 80 : 0);
            amount = Mathf.RoundToInt(amount * (1f + Mathf.Max(0f, goldFind) / 100f) * (Difficulty.Current?.Gold ?? 1f));
            DropGold(pos, amount);
        }
        if (boss)
        {
            DropPotion(pos);
            DropPotion(pos);
        }
        else if (Rng.Chance(elite ? 0.32f : 0.1f) || (potionFind > 0f && Rng.Chance(potionFind / 100f))
                 || (Modifier != null && Modifier.PotionBonusPct > 0f && Rng.Chance(Modifier.PotionBonusPct / 100f)))
        {
            DropPotion(pos);
        }
        int rolls = boss ? 3 : 1;
        float depthBonus = 1f + Mathf.Max(0, ilvl - 1) * 0.02f; // deeper floors slightly better drop rolls
        float chance = boss ? 1f : elite ? 0.42f : 0.16f * (1f + magicFind / 300f) * depthBonus;
        chance = Mathf.Clamp(chance * (Difficulty.Current?.DropChance ?? 1f) * (1f + (Modifier?.DropBonusPct ?? 0f) / 100f), 0f, 1f);
        string classId = Game.I?.Data?.ClassId;
        for (int i = 0; i < rolls; i++)
        {
            if (!boss && !Rng.Chance(chance)) continue;
            var item = ItemGenerator.RandomDrop(ilvl + (boss ? 2 : 0), Rng, magicFind, boss, classId, elite);
            DropItem(pos, item);
        }
        // gems / runes for socketing (D2-style material drops)
        var gd = DataRegistry.GemDrop;
        int gemCount = 0;
        if (boss) gemCount = Rng.Range(Mathf.Max(1, gd.BossMin), Mathf.Max(gd.BossMin, gd.BossMax));
        else
        {
            float gemChance = elite ? gd.Elite : gd.Normal + Mathf.Max(0, ilvl - 1) * gd.DepthPerLevel;
            gemChance = Mathf.Clamp(gemChance, 0f, 0.8f);
            if (Rng.Chance(gemChance)) gemCount = 1;
        }
        for (int i = 0; i < gemCount; i++) DropGem(pos);
    }

    public void OnEnemyKilled(Enemy e)
    {
        Game.I.Data.Kills++;
        // Use the live player's stats: they include the floor modifier's magic-find / gold-find /
        // life-on-kill bonuses, which the base save stats alone do not (greed / arcane modifiers shot).
        var stats = Player != null && IsInstanceValid(Player) && Player.Stats != null
            ? Player.Stats
            : Game.I.Data.ComputeStats();
        DropLoot(e.Position, e.Mlvl, stats.MagicFind + (e.IsGilded ? 40 : 0), e.IsBoss, e.Elite, stats.GoldFind + (e.IsGilded ? 50 : 0), stats.PotionFindPct);
        if (Player != null && IsInstanceValid(Player) && !Player.Dead)
        {
            float heal = stats.LifeOnKill + Player.SumSpecial("heal_onkill", "onkill");
            if (Modifier != null && Modifier.HealOnKillPct > 0f) heal += Player.MaxHp * Modifier.HealOnKillPct / 100f;
            if (heal > 0f) Player.Hp = Mathf.Min(Player.MaxHp, Player.Hp + heal);
            Player.TriggerSpecialProcs("onkill");
        }
        // trial shrine guard tracking
        if (Shrine != null && IsInstanceValid(Shrine)) Shrine.NotifyKilled(e);
        // story: kill / elite / boss objective tracking (skipped in Boss Rush arenas)
        if (!BossRushMode)
            Story.OnEnemyKilled(e, e.Elite, e.IsBoss, e.Def != null ? e.Def.Id : "", Depth);

        if (e.IsBoss)
        {
            BossDefeated = true;
            Shake(6f, 0.5f);
            if (BossRushMode)
            {
                Game.I.OnBossRushBossKilled(e);
                return;
            }
            // boss drop: guaranteed charm (护符) into inventory or on the ground
            var charm = ItemGenerator.RandomCharm(Depth + 2, Rng, rare: Depth >= 9);
            if (charm != null)
            {
                var bd = Game.I.Data;
                if (bd.Inventory.Count < SaveData.InventorySize)
                {
                    bd.Inventory.Add(charm);
                    Codex.OnItemObtained(charm);
                    DropStats.OnItemObtained(charm, "boss");
                    Game.I.Notify($"首领掉落护符：{charm.DisplayName}", charm.RarityColor);
                }
                else DropItem(e.Position, charm);
            }
            // D2-style quest reward: bosses grant extra skill points
            Game.I.Data.SkillPoints += 2;
            Game.I.Notify($"{e.DisplayName}倒下了！通往下一层的阶梯已经开启（技能点 +2）。", new Color("#ffd84a"));
            Stairs?.Refresh();
            if (Depth >= 21 && e.Def != null)
                GrantEndlessBossReward(e.Def.Id, e.Position);
            // boss death lines / ending / chapter-1 victory
            bool firstWardenCh1 = Depth == 3 && !Game.I.Data.DefeatedWarden;
            if (firstWardenCh1)
            {
                Game.I.Data.DefeatedWarden = true;
                Game.I.Save();
            }
            // Relic choice must run BEFORE the death dialogue: BeginAutoDialogue calls CloseAllPanels(),
            // which used to silently close the relic picker and swallow the reward.
            var relicChoices = Relics.PickChoices(Game.I.Data, 2, Seed * 13 + Depth * 71);
            if (relicChoices.Count > 0 && Game.I.Ui != null)
                Game.I.Ui.OpenRelicChoice(relicChoices, () => HandleBossStory(e, firstWardenCh1));
            else
                HandleBossStory(e, firstWardenCh1);
        }
    }

    /// <summary>Endless sovereigns (21+) drop a guaranteed class-legal unique plus bonus embers/skill point.</summary>
    public static string EndlessBossRewardSlot(string bossId) => bossId switch
    {
        "ash_sovereign" => "weapon",
        "frost_sovereign" => "armor",
        "void_herald" => "ring1",
        _ => "weapon",
    };

    private void GrantEndlessBossReward(string bossId, Vector2 at)
    {
        var data = Game.I.Data;
        int tier = Mathf.Max(1, (Depth - 21) / 3 + 1);
        int embers = 20 + tier * 10;
        data.Embers += embers;
        data.SkillPoints += 1;
        DropGem(at);
        DropGem(at);
        string slot = EndlessBossRewardSlot(bossId);
        var unique = ItemGenerator.RandomUniqueForSlot(slot, Depth + 2, Rng, data.ClassId);
        if (unique == null)
            unique = ItemGenerator.RandomUniqueForSlot("weapon", Depth + 2, Rng, data.ClassId);
        if (unique != null)
        {
            if (data.Inventory.Count < SaveData.InventorySize)
            {
                data.Inventory.Add(unique);
                Codex.OnItemObtained(unique);
                DropStats.OnItemObtained(unique, "endless_boss");
                Game.I.Notify($"深渊君王赐予：{unique.DisplayName}（{unique.BaseName}）", unique.RarityColor);
            }
            else
            {
                DropItem(at + new Vector2(18, 0), unique);
            }
        }
        AudioManager.I?.PlaySfx("levelup", -3f, 0.04f);
        Game.I.Notify($"无尽战利品：技能点 +1 · 灰烬 +{embers} · 宝石/符文 ×2", new Color("#ffb040"));
    }

    private void HandleBossStory(Enemy e, bool firstWardenCh1)
    {
        var ui = Game.I?.Ui;
        if (ui == null) return;
        string deathNode = null;
        bool ending = false;
        if (Depth == 3) deathNode = "warden_death_1";
        else if (Depth == 6) deathNode = "butcher_death_1";
        else if (Depth == 9) deathNode = "overlord_death_1";
        else if (Depth == 12) deathNode = "butcher2_death_1";
        else if (Depth == 15 && !Game.I.Data.EndingSeen) { ending = true; }
        if (deathNode != null)
        {
            bool wasCh1 = firstWardenCh1;
            ui.BeginAutoDialogue(deathNode, null, () =>
            {
                Story.Tick();
                if (wasCh1) ui.ShowVictory();
            });
        }
        else if (ending)
        {
            // delay 1.2s so drops / death animation settle, then play the ending dialogue
            GetTree().CreateTimer(1.2f, true, false, true).Timeout += () =>
            {
                if (Game.I == null || !IsInstanceValid(Game.I.Level)) return;
                ui.BeginAutoDialogue("ending_intro_1", "moen", null, lockClose: true);
            };
        }
        else if (Depth == 15)
        {
            // Final boss defeated again on a higher difficulty (the ending already played):
            // the ending dialogue is skipped, but the difficulty clear must still fire so the
            // next difficulty unlocks and the difficulty achievements can be earned.
            Story.OnFinalBossCleared();
            Story.Tick();
        }
        else
        {
            Story.Tick();
        }
    }

    public void TryUseStairs()
    {
        if (BossRushMode) return;
        if (BossLock)
        {
            string bossName = Boss != null && IsInstanceValid(Boss) ? Boss.DisplayName : "守层首领";
            Game.I.Notify($"击败{bossName}后才能继续深入！", UiKit.Red);
            AudioManager.I?.PlaySfx("error", -4f);
            return;
        }
        AudioManager.I?.PlaySfx("stairs", -3f);
        Game.I.Descend();
    }

    public void TryOpenAltar()
    {
        Game.I.Ui.OpenAltar();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Game.I == null || !Game.I.InGame || Game.I.Level != this) return;
        if (Game.I.Ui == null || Game.I.Ui.IsModalOpen || Game.I.Ui.MenuVisible) return;
        if (Player == null || Player.Dead) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                Vector2 wp = GetGlobalMousePosition();
                _holdMove = false;
                Enemy e = GetEnemyAt(wp);
                if (e != null)
                {
                    Player.SetAttackTarget(e);
                    return;
                }
                Pickup p = GetPickupAt(wp);
                if (p != null)
                {
                    Player.WalkToInteract(p.Position, () => p.Collect());
                    return;
                }
                Chest c = GetChestAt(wp);
                if (c != null)
                {
                    Player.WalkToInteract(c.Position, () => c.Open());
                    return;
                }
                Npc npc = GetNpcAt(wp);
                if (npc != null)
                {
                    var targetNpc = npc;
                    Player.WalkToInteract(npc.Position, () => Game.I.Ui.OpenDialogue(targetNpc));
                    return;
                }
                if (Campfire != null && IsInstanceValid(Campfire) && Campfire.Hit(wp))
                {
                    var campRef = Campfire;
                    Player.WalkToInteract(Campfire.Position, () => campRef.Rest());
                    return;
                }
                if (Shrine != null && IsInstanceValid(Shrine) && Shrine.Hit(wp))
                {
                    var shrineRef = Shrine;
                    Player.WalkToInteract(Shrine.Position, () => shrineRef.Activate());
                    return;
                }
                if (Altar != null && IsInstanceValid(Altar) && (Altar.Position + new Vector2(0, -8)).DistanceTo(wp) < 20f)
                {
                    Player.WalkToInteract(Altar.Position, () => Game.I.Ui.OpenAltar());
                    return;
                }
                if (Stairs != null && IsInstanceValid(Stairs) && Stairs.Position.DistanceTo(wp) < 22f)
                {
                    Player.WalkToInteract(Stairs.Position, TryUseStairs);
                    return;
                }
                Player.MoveTo(wp);
                _holdMove = true;
                _holdTimer = 0.2f;
                _lastHoldPos = wp;
            }
            else
            {
                _holdMove = false;
            }
        }
    }
}
