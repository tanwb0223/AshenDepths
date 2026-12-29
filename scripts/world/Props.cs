using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Ground item / gold / potion pickup with label and loot beam.</summary>
public partial class Pickup : Node2D
{
    public enum Kind { Item, Gold, Potion }

    public Kind Type;
    public ItemInstance Item;
    public int GoldAmount;
    public Level Level;
    /// <summary>Region depth owning this pickup's persistent save record (0 when transient / Boss Rush).</summary>
    public int SaveRegion;
    /// <summary>Reference to the entry in RegionStates[SaveRegion].Pickups; removed on collection.</summary>
    public WorldPickupSave SaveRecord;

    private Sprite2D _icon, _beam;
    private DrawNode _label;
    private float _t;
    private bool _collected;
    private const int Cell = 48;

    public override void _Ready()
    {
        _t = GD.Randf() * 6f;
        var tex = UiKit.Tex("items/items.png");
        string iconName = Type switch
        {
            Kind.Gold => "gold",
            Kind.Potion => "potion_red",
            _ => null,
        };
        int idx = Type == Kind.Item && Item != null ? Item.IconIndex : DataRegistry.IconIndex[iconName ?? "unknown"];
        _icon = new Sprite2D
        {
            Texture = tex,
            RegionEnabled = true,
            RegionRect = new Rect2((idx % 4) * Cell, (idx / 4) * Cell, Cell, Cell),
            Offset = new Vector2(0, -20),
            Scale = Vector2.One * 0.5f,
        };
        AddChild(_icon);

        if (Type == Kind.Item && Item != null)
        {
            var rc = Item.RarityColor;
            if (Item.RarityEnum >= ItemRarity.Magic)
            {
                _beam = new Sprite2D
                {
                    Texture = UiKit.Tex("fx/beam.png"),
                    Modulate = new Color(rc.R, rc.G, rc.B, Item.RarityEnum == ItemRarity.Magic ? 0.4f : 0.7f),
                    Position = new Vector2(0, -22),
                    ZIndex = -1,
                };
                AddChild(_beam);
            }
            _label = new DrawNode
            {
                ZIndex = 2,
                OnDraw = d => UiKit.DrawText(d, Item.DisplayName, 0, -32, Item.RarityColor, 12, outline: true, align: 1),
            };
            AddChild(_label);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        if (_icon != null) _icon.Position = new Vector2(0, Mathf.Sin(_t * 2.2f) * 1.5f);
        if (_beam != null) _beam.Modulate = new Color(_beam.Modulate.R, _beam.Modulate.G, _beam.Modulate.B, (Item.RarityEnum == ItemRarity.Magic ? 0.32f : 0.55f) + 0.12f * Mathf.Sin(_t * 3f));
        if (Type == Kind.Item) return;
        var p = Level.Player;
        if (p != null && IsInstanceValid(p) && !p.Dead && Position.DistanceTo(p.Position) < 20f) Collect();
    }

    public void Collect()
    {
        // QueueFree is deferred to end of frame; guard against click + auto-pickup
        // firing twice in the same frame (duplicates gold/potions or adds the same item twice).
        if (_collected) return;
        var data = Game.I.Data;
        if (Type == Kind.Item)
        {
            if (Item == null) return;
            if (data.Inventory.Count >= SaveData.InventorySize)
            {
                Game.I.Notify("背包已满！", UiKit.Red);
                AudioManager.I?.PlaySfx("error", -8f);
                return;
            }
            _collected = true;
            ClearSaveRecord();
            data.Inventory.Add(Item);
            Codex.OnItemObtained(Item);
            DropStats.OnItemObtained(Item, "pickup");
            AudioManager.I?.PlaySfx("pickup", -6f, 0.08f);
            if (Item.RarityEnum >= ItemRarity.Rare)
                Game.I.Notify($"获得：{Item.DisplayName}（{Item.BaseName}）", Item.RarityColor);
            QueueFree();
        }
        else if (Type == Kind.Gold)
        {
            _collected = true;
            ClearSaveRecord();
            data.Gold += GoldAmount;
            AudioManager.I?.PlaySfx("gold", -7f, 0.1f);
            QueueFree();
        }
        else
        {
            // at the stack cap, potions are never left unpickable: convert into gold instead
            if (data.Potions >= SaveData.MaxPotions)
            {
                _collected = true;
                ClearSaveRecord();
                const int overflowGold = 20;
                data.Gold += overflowGold;
                AudioManager.I?.PlaySfx("gold", -7f, 0.1f);
                Game.I.Notify($"药水已满（{SaveData.MaxPotions}），折算为 {overflowGold} 金币", UiKit.Muted);
                QueueFree();
                return;
            }
            _collected = true;
            ClearSaveRecord();
            data.Potions++;
            AudioManager.I?.PlaySfx("pickup", -7f, 0.12f);
            QueueFree();
        }
    }

    private void ClearSaveRecord()
    {
        if (SaveRecord == null || SaveRegion <= 0 || Level == null || !IsInstanceValid(Level) || Level.Map == null) return;
        Level.Map.RegionSave(SaveRegion).Pickups?.Remove(SaveRecord);
        SaveRecord = null;
    }
}

/// <summary>Loot chest: click to open, drops gold, potion and two items.</summary>
public partial class Chest : Node2D
{
    public Level Level;
    public int LootIlvl = 1;
    public int RegionDepth = -1;
    public bool Opened;

    private Sprite2D _sprite;
    private DrawNode _label;

    public override void _Ready()
    {
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex("props/chest.png"),
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 48, 48),
            Offset = new Vector2(0, -24),
            Scale = Vector2.One * 0.5f,
        };
        AddChild(_sprite);
        _label = new DrawNode
        {
            ZIndex = 2,
            OnDraw = d =>
            {
                if (!Opened) UiKit.DrawText(d, "宝箱", 0, -36, UiKit.Gold, 12, outline: true, align: 1);
            },
        };
        AddChild(_label);
    }

    public void Open()
    {
        if (Opened) return;
        Opened = true;
        if (RegionDepth > 0 && Level?.Map != null) Level.Map.RegionSave(RegionDepth).ChestOpened = true;
        _sprite.RegionRect = new Rect2(48, 0, 48, 48);
        _label.QueueRedraw();
        AudioManager.I?.PlaySfx("chest_open", -4f);
        var rng = Level.Rng;
        // Player.Stats includes the floor modifier's magic find bonus (greed / arcane)
        float mf = Level.Player != null && IsInstanceValid(Level.Player) && Level.Player.Stats != null
            ? Level.Player.Stats.MagicFind
            : Game.I.Data.ComputeStats().MagicFind;
        Level.DropGold(Position, rng.Range(15, 35) * LootIlvl);
        Level.DropPotion(Position);
        for (int i = 0; i < 2; i++)
            Level.DropItem(Position, ItemGenerator.RandomDrop(LootIlvl + 1, rng, mf, false, Game.I?.Data?.ClassId));
        Game.I.Notify("你打开了宝箱。", UiKit.Gold);
        if (RegionDepth > 0) Level.CheckRegionExploration(RegionDepth);
    }
}

/// <summary>Stairs to the next floor (locked while the boss lives).</summary>
public partial class Stairs : Node2D
{
    public Level Level;
    public int GateDepth = -1;
    private Sprite2D _sprite;
    private PointLight2D _light;
    private DrawNode _label;
    private float _t;

    public override void _Ready()
    {
        _sprite = new Sprite2D { Texture = UiKit.Tex("tiles/stairs.png"), Scale = Vector2.One * 0.5f };
        AddChild(_sprite);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = new Color(1f, 0.62f, 0.3f),
            Energy = 0.7f,
            TextureScale = 0.7f,
            Position = new Vector2(0, 0),
        };
        AddChild(_light);
        _label = new DrawNode { ZIndex = 3, OnDraw = DrawLabel };
        AddChild(_label);
    }

    public bool IsLocked => GateDepth > 0 && Level?.Map != null ? Level.Map.IsExitLocked(GateDepth) : Level.BossLock;

    private void DrawLabel(DrawNode d)
    {
        bool locked = IsLocked;
        UiKit.DrawText(d, locked ? "被封印的关隘" : (GateDepth > 0 ? $"通往第 {GateDepth + 1} 区" : "下层入口"),
            0, -38, locked ? UiKit.Red : UiKit.Gold, 12, outline: true, align: 1);
    }

    public void Refresh()
    {
        _label.QueueRedraw();
        if (_light != null) _light.Color = new Color(1f, 0.85f, 0.5f);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        _light.Energy = 0.62f + 0.14f * Mathf.Sin(_t * 3f);
        if (IsLocked && (int)(_t * 2f) % 2 == 0) _label.QueueRedraw();
    }
}

/// <summary>Animated brazier torch with flickering light and embers.</summary>
public partial class Torch : Node2D
{
    public Level Level;
    private Sprite2D _sprite;
    private PointLight2D _light;
    private float _t;
    private float _emberTimer;

    public override void _Ready()
    {
        _t = GD.Randf() * 10f;
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex("props/brazier.png"),
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 32, 64),
            Offset = new Vector2(0, -28),
            Scale = Vector2.One * 0.5f,
        };
        AddChild(_sprite);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = new Color(1f, 0.6f, 0.28f),
            Energy = 0.85f,
            TextureScale = 1.05f,
            Position = new Vector2(0, -18),
        };
        AddChild(_light);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        int f = (int)(_t * 8f) % 4;
        _sprite.RegionRect = new Rect2(f * 32, 0, 32, 64);
        _light.Energy = 0.8f + 0.1f * Mathf.Sin(_t * 7.3f) + 0.05f * Mathf.Sin(_t * 13.1f);
        _emberTimer -= dt;
        if (_emberTimer <= 0f)
        {
            _emberTimer = 0.35f + GD.Randf() * 0.6f;
            Level?.Embers(Position + new Vector2(GD.Randf() * 6f - 3f, -22f), 1);
        }
    }
}


/// <summary>Offering altar in the start room: spends gold on healing, potions and random gear.</summary>
public partial class Altar : Node2D
{
    public Level Level;
    private Sprite2D _sprite;
    private PointLight2D _light;
    private DrawNode _label;
    private float _t;
    private float _emberTimer;

    public override void _Ready()
    {
        _t = GD.Randf() * 6f;
        _sprite = new Sprite2D { Texture = UiKit.Tex("props/altar.png"), Offset = new Vector2(0, -16), Scale = Vector2.One * 0.5f };
        AddChild(_sprite);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = new Color(1f, 0.68f, 0.34f),
            Energy = 0.7f,
            TextureScale = 0.85f,
            Position = new Vector2(0, -16),
        };
        AddChild(_light);
        _label = new DrawNode
        {
            ZIndex = 3,
            OnDraw = d => UiKit.DrawText(d, "供奉祭坛", 0, -38, UiKit.Gold, 12, outline: true, align: 1),
        };
        AddChild(_label);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        _light.Energy = 0.65f + 0.12f * Mathf.Sin(_t * 3.4f) + 0.04f * Mathf.Sin(_t * 8.1f);
        _emberTimer -= dt;
        if (_emberTimer <= 0f)
        {
            _emberTimer = 0.5f + GD.Randf() * 0.7f;
            Level?.Embers(Position + new Vector2(GD.Randf() * 8f - 4f, -22f), 1);
        }
    }
}

/// <summary>
/// Emberside campfire in the start room: 4-frame animated flame + warm light + embers.
/// Purely visual anchor for the story hub (no interaction).
/// </summary>
public partial class Campfire : Node2D
{
    public Level Level;
    public int RegionDepth = -1;
    public bool Rested;
    private Sprite2D _sprite;
    private PointLight2D _light;
    private DrawNode _label;
    private float _t;
    private float _emberTimer;

    public bool Hit(Vector2 worldPos) => (Position + new Vector2(0, -8)).DistanceTo(worldPos) < 20f;

    /// <summary>Rest at the campfire once per floor: restore 50% HP/MP, clear ailments, small ember gift.</summary>
    public void Rest()
    {
        if (Rested || Level == null) return;
        var p = Level.Player;
        if (p == null || !IsInstanceValid(p) || p.Dead) return;
        Rested = true;
        if (RegionDepth > 0 && Level?.Map != null) Level.Map.RegionSave(RegionDepth).CampfireRested = true;
        float heal = p.MaxHp * 0.5f;
        p.Hp = Mathf.Min(p.MaxHp, p.Hp + heal);
        p.Mp = Mathf.Min(p.MaxMp, p.Mp + p.MaxMp * 0.5f);
        p.ClearStatuses();
        Game.I.Notify("你在营火旁休息：恢复 50% 生命与法力，并净化了异常状态。", UiKit.Gold);
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.2f, new Color("#ffb040"), loop: true, fadeOut: 0.45f, endScale: 0.9f);
        Level.SpawnParticles(Position + new Vector2(0, -12), 12, new Color("#ffb040"), 20f, 80f, 0.7f, 2f, -40f);
        AudioManager.I?.PlaySfx("potion", -8f, 0.05f);
        _label?.QueueRedraw();
        if (RegionDepth > 0) Level.CheckRegionExploration(RegionDepth);
    }

    private void DrawLabel(DrawNode d)
    {
        UiKit.DrawText(d, Rested ? "已休整" : "余烬营火（点击休息）", 0, -36, Rested ? UiKit.Muted : new Color("#ffb040"), 10, outline: true, align: 1);
    }

    public override void _Ready()
    {
        _t = GD.Randf() * 10f;
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex("props/brazier.png"),
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 32, 64),
            Offset = new Vector2(0, -28),
            Scale = new Vector2(0.75f, 0.675f),
            Modulate = new Color(1.15f, 1.05f, 0.95f),
        };
        AddChild(_sprite);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = new Color(1f, 0.68f, 0.34f),
            Energy = 1.05f,
            TextureScale = 1.75f,
            Position = new Vector2(0, -18),
        };
        AddChild(_light);
        _label = new DrawNode { ZIndex = 3, OnDraw = DrawLabel };
        AddChild(_label);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        int f = (int)(_t * 7f) % 4;
        if (_sprite != null) _sprite.RegionRect = new Rect2(f * 32, 0, 32, 64);
        if (_light != null) _light.Energy = 0.98f + 0.12f * Mathf.Sin(_t * 6.1f) + 0.06f * Mathf.Sin(_t * 11.7f);
        _emberTimer -= dt;
        if (_emberTimer <= 0f)
        {
            _emberTimer = 0.28f + GD.Randf() * 0.5f;
            Level?.Embers(Position + new Vector2(GD.Randf() * 10f - 5f, -24f), 1);
        }
    }
}

/// <summary>
/// One-time shrine found on floors 2+: click to receive a random instant boon
/// (life blessing / wealth / embers). Deterministic kind per floor seed & position.
/// </summary>
public partial class Shrine : Node2D
{
    public Level Level;
    public int RegionDepth = -1;
    public int Kind; // 0 = life, 1 = wealth, 2 = ember
    public bool Used;

    private Sprite2D _sprite;
    private PointLight2D _light;
    private DrawNode _label;
    private float _t;

    public int ForcedKind = -1;
    public bool TrialActive { get; private set; }
    private readonly List<Enemy> _guards = new();

    public string KindName => Kind == 0 ? "生命神龛" : Kind == 1 ? "财富神龛" : Kind == 2 ? "余烬神龛" : "试炼神龛";
    private Color KindColor => Kind == 0 ? new Color("#7ae06a") : Kind == 1 ? new Color("#ffd45a") : Kind == 2 ? new Color("#ff9a3c") : new Color("#e07aff");

    /// <summary>Number of guards spawned by a trial shrine at the given depth.</summary>
    public static int TrialGuardCount(int depth) => depth >= 9 ? 4 : 3;

    /// <summary>Monster used for trial guards, scaled with depth.</summary>
    public static string TrialGuardMonster(int depth) =>
        depth >= 10 ? "deathknight" :
        depth >= 8 ? "frostknight" :
        depth >= 7 ? "wraith" :
        depth >= 6 ? "hellhound" :
        depth >= 5 ? "bone_knight" :
        depth >= 4 ? "stormbat" : "skeleton";

    public override void _Ready()
    {
        var rng = new Rng((Level?.Seed ?? 1) * 53 + (int)Position.X * 7 + (int)Position.Y * 13 + 11);
        Kind = ForcedKind >= 0 ? ForcedKind : rng.Next(4);
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex("props/altar.png"),
            Offset = new Vector2(0, -14),
            Scale = Vector2.One * 0.42f,
            Modulate = Kind == 0 ? new Color(0.55f, 1.05f, 0.55f) : Kind == 1 ? new Color(1.1f, 0.98f, 0.6f) : Kind == 2 ? new Color(1.1f, 0.72f, 0.5f) : new Color(1.05f, 0.62f, 1.05f),
        };
        AddChild(_sprite);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = KindColor,
            Energy = 0.65f,
            TextureScale = 0.75f,
            Position = new Vector2(0, -12),
        };
        AddChild(_light);
        _label = new DrawNode { ZIndex = 3, OnDraw = DrawLabel };
        AddChild(_label);
    }

    public bool Hit(Vector2 worldPos) => !Used && (Position + new Vector2(0, -8)).DistanceTo(worldPos) < 20f;

    private void DrawLabel(DrawNode d)
    {
        if (Used) return;
        UiKit.DrawText(d, $"{KindName}（点击）", 0, -36, KindColor, 10, outline: true, align: 1);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_light != null && IsInstanceValid(_light))
            _light.Energy = TrialActive ? 0.8f + 0.2f * Mathf.Sin(_t * 6.5f) : Used ? 0f : 0.55f + 0.12f * Mathf.Sin(_t * 3.2f);
    }

    public void Activate()
    {
        if (Used || Level == null) return;
        if (Kind == 3)
        {
            StartTrial();
            return;
        }
        Used = true;
        if (RegionDepth > 0 && Level?.Map != null) Level.Map.RegionSave(RegionDepth).ShrineUsed = true;
        var data = Game.I.Data;
        var p = Level.Player;
        if (Kind == 0)
        {
            if (p != null && IsInstanceValid(p))
            {
                p.Hp = Mathf.Min(p.MaxHp, p.Hp + p.MaxHp * 0.45f);
                p.Mp = Mathf.Min(p.MaxMp, p.Mp + p.MaxMp * 0.45f);
                p.ClearStatuses();
                Level.FloatingText(Position + new Vector2(0, -34), "生命祝福", new Color("#7ae06a"), 12);
            }
            Game.I.Notify("生命神龛：恢复 45% 生命与法力并净化异常状态。", new Color("#7ae06a"));
        }
        else if (Kind == 1)
        {
            int gold = 40 + Level.Depth * 8;
            data.Gold += gold;
            if (data.Potions < SaveData.MaxPotions) data.Potions++;
            else data.Gold += 20;
            Game.I.Notify($"财富神龛：获得 {gold} 金币与 1 瓶药水。", new Color("#ffd45a"));
        }
        else
        {
            int embers = 18 + Level.Depth * 3;
            data.Embers += embers;
            var rng = new Rng(Level.Seed * 17 + Level.Depth * 41 + 5);
            if (rng.Chance(0.5f) && data.Inventory.Count < SaveData.InventorySize)
            {
                var drop = ItemGenerator.RandomDrop(Level.Depth + 1, rng, 25f, false, data.ClassId);
                if (drop != null)
                {
                    data.Inventory.Add(drop);
                    Codex.OnItemObtained(drop);
                    DropStats.OnItemObtained(drop, "shrine");
                    Game.I.Notify($"余烬神龛：灰烬 +{embers}，并获得 {drop.DisplayName}（{drop.BaseName}）。", drop.RarityColor);
                }
                else Game.I.Notify($"余烬神龛：灰烬 +{embers}。", new Color("#ff9a3c"));
            }
            else Game.I.Notify($"余烬神龛：灰烬 +{embers}。", new Color("#ff9a3c"));
        }
        Achievements.OnEvent("shrine");
        AudioManager.I?.PlaySfx("chest_open", -6f, 0.05f);
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.25f, KindColor, loop: true, fadeOut: 0.45f, endScale: 1.0f);
        Level.SpawnParticles(Position + new Vector2(0, -12), 14, KindColor, 25f, 90f, 0.6f, 2f, -30f);
        if (_sprite != null) _sprite.Modulate = new Color(0.35f, 0.33f, 0.42f);
        if (_light != null) _light.Energy = 0f;
        _label?.QueueRedraw();
        if (RegionDepth > 0) Level.CheckRegionExploration(RegionDepth);
    }

    /// <summary>Restores an in-progress trial after region streaming / reload; only undefeated guards respawn.</summary>
    public void RestoreTrial(WorldRegionSave save)
    {
        if (Used || Kind != 3 || Level == null || save == null || !save.ShrineTrialActive) return;
        Used = true;
        TrialActive = false;
        _guards.Clear();
        SpawnTrialGuards(save, announce: false);
        if (_sprite != null) _sprite.Modulate = new Color(0.35f, 0.33f, 0.42f);
        _label?.QueueRedraw();
        if (!TrialActive) CompleteTrial();
    }

    private int SaveDepth => RegionDepth > 0 ? RegionDepth : Level.Depth;

    private void StartTrial()
    {
        var save = Level.Map.RegionSave(SaveDepth);
        save.ShrineTrialActive = true;
        save.ShrineTrialDead = new List<int>();
        Used = true;
        save.ShrineUsed = true;
        SpawnTrialGuards(save, announce: true);
        Achievements.OnEvent("shrine");
        Game.I.Notify(TrialActive ? $"试炼开始：击败 {_guards.Count} 名守卫以领取奖励！" : "试炼神龛的守卫未能出现……", new Color("#e07aff"));
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.25f, KindColor, loop: true, fadeOut: 0.45f, endScale: 1.0f);
        _label?.QueueRedraw();
        if (!TrialActive) CompleteTrial();
    }

    private void SpawnTrialGuards(WorldRegionSave save, bool announce)
    {
        int depth = SaveDepth;
        int count = TrialGuardCount(depth);
        string mid = TrialGuardMonster(depth);
        if (!DataRegistry.Monsters.ContainsKey(mid)) mid = "skeleton";
        save.ShrineTrialDead ??= new List<int>();
        Vector2[] offs = { new(26, 6), new(-26, 6), new(0, 30), new(0, -26) };
        for (int i = 0; i < count; i++)
        {
            if (save.ShrineTrialDead.Contains(i)) continue;
            Vector2 pos = Position + offs[i % offs.Length];
            if (Level.Map.IsBlockedAt(pos, 8f)) pos = Position + new Vector2(0, 34 + i * 5);
            bool elite = i == 0 && depth >= 6;
            var g = Level.SpawnEnemy(mid, pos, elite, depth);
            if (g != null)
            {
                g.Aggro = true;
                g.TrialGuardIndex = i;
                _guards.Add(g);
            }
        }
        TrialActive = _guards.Count > 0;
        if (!announce) return;
        if (_sprite != null) _sprite.Modulate = new Color(0.35f, 0.33f, 0.42f);
    }

    public void NotifyKilled(Enemy e)
    {
        if (!TrialActive || e == null || e.TrialGuardIndex < 0 || !_guards.Contains(e)) return;
        _guards.Remove(e);
        if (Level?.Map != null)
        {
            var save = Level.Map.RegionSave(SaveDepth);
            save.ShrineTrialDead ??= new List<int>();
            if (!save.ShrineTrialDead.Contains(e.TrialGuardIndex)) save.ShrineTrialDead.Add(e.TrialGuardIndex);
        }
        if (_guards.Count <= 0) CompleteTrial();
        else Game.I.Notify($"试炼守卫剩余 {_guards.Count} 名。", new Color("#e07aff"));
    }

    private void CompleteTrial()
    {
        TrialActive = false;
        if (Level == null) return;
        var data = Game.I.Data;
        // relics: trial shrines offer a choice of two unowned relics (when available)
        var relicChoices = Relics.PickChoices(data, 2);
        if (relicChoices.Count > 0 && Game.I.Ui != null)
        {
            Game.I.Ui.OpenRelicChoice(relicChoices, () => GrantTrialRewards());
            return;
        }
        GrantTrialRewards();
    }

    private void GrantTrialRewards()
    {
        if (Level == null) return;
        var data = Game.I.Data;
        int depth = RegionDepth > 0 ? RegionDepth : Level.Depth;
        int gold = 60 + depth * 10;
        int embers = 25 + depth * 4;
        data.Gold += gold;
        data.Embers += embers;
        if (data.Potions < SaveData.MaxPotions) data.Potions++;
        var rng = new Rng(Level.Seed * 29 + depth * 61 + 7);
        var drop = ItemGenerator.RandomDrop(depth + 2, rng, 60f, true, data.ClassId);
        var trialCharm = ItemGenerator.RandomCharm(depth + 1, rng, rare: depth >= 10);
        if (trialCharm != null)
        {
            if (data.Inventory.Count < SaveData.InventorySize)
            {
                data.Inventory.Add(trialCharm);
                Codex.OnItemObtained(trialCharm);
                DropStats.OnItemObtained(trialCharm, "shrine_trial");
                Game.I.Notify($"试炼奖励护符：{trialCharm.DisplayName}", trialCharm.RarityColor);
            }
            else Level.DropItem(Position + new Vector2(14, 20), trialCharm);
        }
        string extra = "";
        if (drop != null)
        {
            if (data.Inventory.Count < SaveData.InventorySize)
            {
                data.Inventory.Add(drop);
                Codex.OnItemObtained(drop);
                DropStats.OnItemObtained(drop, "shrine_trial");
                extra = $"，获得 {drop.DisplayName}";
            }
            else
            {
                Level.DropItem(Position + new Vector2(0, 20), drop);
                extra = $"，{drop.DisplayName} 已掉落在脚边";
            }
        }
        if (Level?.Map != null)
        {
            var save = Level.Map.RegionSave(SaveDepth);
            save.ShrineTrialActive = false;
            save.ShrineTrialDead = new List<int>();
        }
        Achievements.OnEvent("trial_clear");
        Game.I.Notify($"试炼完成：金币 +{gold}、灰烬 +{embers}、药水 +1{extra}！", new Color("#e07aff"));
        AudioManager.I?.PlaySfx("levelup", -4f, 0.05f);
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.25f, KindColor, loop: true, fadeOut: 0.6f, endScale: 1.2f);
        Level.SpawnParticles(Position + new Vector2(0, -12), 22, KindColor, 30f, 110f, 0.7f, 2f, -20f);
        if (_sprite != null) _sprite.Modulate = new Color(0.35f, 0.33f, 0.42f);
        if (_light != null) _light.Energy = 0f;
        _label?.QueueRedraw();
        Level.CheckRegionExploration(SaveDepth);
    }
}

/// <summary>
/// Vow stele (depth 2+): click to summon an elite pack. Defeating every guard fulfills the vow
/// once and grants gold, embers and a guaranteed rare-or-better item. Progress persists per region.
/// </summary>
public partial class Stele : Node2D
{
    public Level Level;
    public int RegionDepth = -1;
    public bool Used;
    public bool TrialActive { get; private set; }
    private readonly List<Enemy> _guards = new();

    private Sprite2D _sprite;
    private PointLight2D _light;
    private DrawNode _label;
    private float _t;

    private static readonly Color SteleColor = new Color("#ff5a7a");

    /// <summary>Number of guards guarding a vow stele at the given depth (the first is always elite).</summary>
    public static int GuardCount(int depth) => depth >= 9 ? 4 : depth >= 5 ? 3 : 2;

    private int SaveDepth => RegionDepth > 0 ? RegionDepth : Level.Depth;

    public bool Hit(Vector2 worldPos) => !Used && (Position + new Vector2(0, -8)).DistanceTo(worldPos) < 22f;

    public override void _Ready()
    {
        _t = GD.Randf() * 8f;
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex("props/altar.png"),
            Offset = new Vector2(0, -16),
            Scale = Vector2.One * 0.5f,
            Modulate = new Color(1.25f, 0.42f, 0.48f),
        };
        AddChild(_sprite);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = SteleColor,
            Energy = 0.7f,
            TextureScale = 0.85f,
            Position = new Vector2(0, -14),
        };
        AddChild(_light);
        _label = new DrawNode { ZIndex = 3, OnDraw = DrawLabel };
        AddChild(_label);
    }

    private void DrawLabel(DrawNode d)
    {
        if (!Used) UiKit.DrawText(d, "誓约石碑（点击挑战）", 0, -38, SteleColor, 10, outline: true, align: 1);
        else if (TrialActive) UiKit.DrawText(d, "誓约试炼进行中", 0, -38, SteleColor, 10, outline: true, align: 1);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_light != null && IsInstanceValid(_light))
            _light.Energy = TrialActive ? 0.85f + 0.2f * Mathf.Sin(_t * 6.5f) : Used ? 0f : 0.6f + 0.12f * Mathf.Sin(_t * 3.4f);
    }

    public void Activate()
    {
        if (Used || Level == null || Level.Map == null) return;
        var save = Level.Map.RegionSave(SaveDepth);
        save.SteleUsed = true;
        save.SteleActive = true;
        save.SteleDead = new List<int>();
        Used = true;
        SpawnGuards(save, announce: true);
        Game.I.Notify(TrialActive ? $"誓约试炼开始：击败 {_guards.Count} 名守卫（含 1 名精英）以兑现誓约！" : "誓约石碑没有任何回应……", SteleColor);
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.25f, SteleColor, loop: true, fadeOut: 0.45f, endScale: 1.0f);
        _label?.QueueRedraw();
        if (!TrialActive) Complete();
    }

    /// <summary>Restores an in-progress vow challenge after region streaming / reload; only surviving guards respawn.</summary>
    public void RestoreTrial(WorldRegionSave save)
    {
        if (Used || Level == null || save == null || !save.SteleActive) return;
        Used = true;
        TrialActive = false;
        _guards.Clear();
        SpawnGuards(save, announce: false);
        if (_sprite != null) _sprite.Modulate = new Color(0.62f, 0.30f, 0.34f);
        _label?.QueueRedraw();
        if (!TrialActive) Complete();
    }

    private void SpawnGuards(WorldRegionSave save, bool announce)
    {
        int depth = SaveDepth;
        int count = GuardCount(depth);
        string eliteId = Shrine.TrialGuardMonster(depth);
        string addId = Shrine.TrialGuardMonster(Mathf.Max(2, depth - 2));
        if (!DataRegistry.Monsters.ContainsKey(eliteId)) eliteId = "skeleton";
        if (!DataRegistry.Monsters.ContainsKey(addId)) addId = "skeleton";
        save.SteleDead ??= new List<int>();
        Vector2[] offs = { new(28, 8), new(-28, 8), new(0, 34), new(0, -30) };
        for (int i = 0; i < count; i++)
        {
            if (save.SteleDead.Contains(i)) continue;
            Vector2 pos = Position + offs[i % offs.Length];
            if (Level.Map.IsBlockedAt(pos, 8f)) pos = Position + new Vector2(0, 36 + i * 6);
            var g = Level.SpawnEnemy(i == 0 ? eliteId : addId, pos, i == 0, depth);
            if (g != null)
            {
                g.Aggro = true;
                g.SteleGuardIndex = i;
                _guards.Add(g);
            }
        }
        TrialActive = _guards.Count > 0;
        if (!announce) return;
        if (_sprite != null) _sprite.Modulate = new Color(0.62f, 0.30f, 0.34f);
    }

    public void NotifyKilled(Enemy e)
    {
        if (!TrialActive || e == null || e.SteleGuardIndex < 0 || !_guards.Contains(e)) return;
        _guards.Remove(e);
        if (Level?.Map != null)
        {
            var save = Level.Map.RegionSave(SaveDepth);
            save.SteleDead ??= new List<int>();
            if (!save.SteleDead.Contains(e.SteleGuardIndex)) save.SteleDead.Add(e.SteleGuardIndex);
        }
        if (_guards.Count <= 0) Complete();
        else Game.I.Notify($"誓约守卫剩余 {_guards.Count} 名。", SteleColor);
    }

    private void Complete()
    {
        TrialActive = false;
        if (Level == null) return;
        var data = Game.I.Data;
        int depth = SaveDepth;
        int gold = 80 + depth * 12;
        int embers = 30 + depth * 5;
        data.Gold += gold;
        data.Embers += embers;
        var rng = new Rng(Level.Seed * 37 + depth * 53 + 9);
        var drop = ItemGenerator.RandomDrop(depth + 3, rng, 90f, true, data.ClassId, true);
        string extra = "";
        if (drop != null)
        {
            if (data.Inventory.Count < SaveData.InventorySize)
            {
                data.Inventory.Add(drop);
                Codex.OnItemObtained(drop);
                DropStats.OnItemObtained(drop, "vow_stele");
                extra = $"，获得 {drop.DisplayName}";
            }
            else
            {
                Level.DropItem(Position + new Vector2(0, 22), drop);
                extra = $"，{drop.DisplayName} 已掉落在脚边";
            }
        }
        if (Level?.Map != null)
        {
            var save = Level.Map.RegionSave(SaveDepth);
            save.SteleActive = false;
            save.SteleDead = new List<int>();
        }
        Game.I.Notify($"誓约达成：金币 +{gold}、灰烬 +{embers}{extra}！", SteleColor);
        AudioManager.I?.PlaySfx("levelup", -4f, 0.05f);
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.3f, SteleColor, loop: true, fadeOut: 0.5f, endScale: 1.2f);
        Level.SpawnParticles(Position + new Vector2(0, -12), 18, SteleColor, 28f, 100f, 0.7f, 2f, -20f);
        if (_sprite != null) _sprite.Modulate = new Color(0.32f, 0.27f, 0.32f);
        if (_light != null) _light.Energy = 0f;
        _label?.QueueRedraw();
        Level.CheckRegionExploration(depth);
    }
}

/// <summary>
/// One-time collectible resource node placed in a region (0 = ore vein, 1 = ember crystal,
/// 2 = herb). Click to gather; the collected index persists in the region save.
/// </summary>
public partial class GatherNode : Node2D
{
    public Level Level;
    public int RegionDepth = -1;
    public int SpotIndex = -1;
    public int Kind;
    public bool Consumed;

    private DrawNode _body;
    private DrawNode _label;
    private PointLight2D _light;
    private float _t;

    public string KindName => Kind == 0 ? "矿脉" : Kind == 1 ? "灰烬结晶" : "药草";
    public Color KindColor => Kind == 0 ? new Color("#ffe066") : Kind == 1 ? new Color("#ff9a3c") : new Color("#8ae06a");

    private int SaveDepth => RegionDepth > 0 ? RegionDepth : Level.Depth;

    public bool Hit(Vector2 worldPos) => !Consumed && (Position + new Vector2(0, -6)).DistanceTo(worldPos) < 20f;

    public override void _Ready()
    {
        _t = GD.Randf() * 6f;
        _body = new DrawNode { OnDraw = DrawBody, ZIndex = 1 };
        AddChild(_body);
        _label = new DrawNode { OnDraw = DrawLabel, ZIndex = 3 };
        AddChild(_label);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = KindColor,
            Energy = 0.35f,
            TextureScale = 0.5f,
            Position = new Vector2(0, -8),
        };
        AddChild(_light);
    }

    private void DrawBody(DrawNode d)
    {
        var c = Consumed ? new Color(0.32f, 0.30f, 0.36f) : KindColor;
        if (Kind == 0)
        {
            d.DrawRect(new Rect2(-9, -6, 18, 10), new Color(0.28f, 0.26f, 0.32f));
            d.DrawRect(new Rect2(-6, -11, 12, 6), new Color(0.36f, 0.34f, 0.40f));
            if (!Consumed)
            {
                d.DrawRect(new Rect2(-5, -8, 2, 2), c);
                d.DrawRect(new Rect2(2, -5, 2, 2), c);
                d.DrawRect(new Rect2(-1, -10, 2, 2), c);
            }
        }
        else if (Kind == 1)
        {
            d.DrawRect(new Rect2(-9, -1, 18, 2), new Color(0.25f, 0.20f, 0.24f));
            d.DrawColoredPolygon(new[] { new Vector2(0, -18), new Vector2(7, -6), new Vector2(0, 0), new Vector2(-7, -6) }, c);
            if (!Consumed)
                d.DrawColoredPolygon(new[] { new Vector2(0, -15), new Vector2(3, -6), new Vector2(-3, -6) }, new Color(1f, 0.95f, 0.75f, 0.6f));
        }
        else
        {
            d.DrawRect(new Rect2(-1, -10, 2, 10), new Color(0.30f, 0.46f, 0.24f));
            d.DrawColoredPolygon(new[] { new Vector2(-1, -6), new Vector2(-8, -11), new Vector2(-2, -12) }, c);
            d.DrawColoredPolygon(new[] { new Vector2(1, -5), new Vector2(8, -9), new Vector2(2, -10) }, c);
            d.DrawColoredPolygon(new[] { new Vector2(0, -10), new Vector2(-2, -15), new Vector2(2, -15) }, c);
        }
    }

    private void DrawLabel(DrawNode d)
    {
        UiKit.DrawText(d, Consumed ? "已采集" : $"{KindName}（点击采集）", 0, -30, Consumed ? UiKit.Muted : KindColor, 9, outline: true, align: 1);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_light != null && IsInstanceValid(_light))
            _light.Energy = Consumed ? 0f : 0.32f + 0.08f * Mathf.Sin(_t * 3.6f);
    }

    public void Gather()
    {
        if (Consumed || Level == null || Level.Map == null) return;
        var data = Game.I?.Data;
        if (data == null) return;
        Consumed = true;
        var save = Level.Map.RegionSave(SaveDepth);
        save.GatheredNodes ??= new List<int>();
        if (SpotIndex >= 0 && !save.GatheredNodes.Contains(SpotIndex)) save.GatheredNodes.Add(SpotIndex);
        int depth = SaveDepth;
        var rng = new Rng(Level.Seed * 43 + depth * 29 + SpotIndex * 7 + 3);
        if (Kind == 0)
        {
            int embers = 8 + depth * 2;
            data.Embers += embers;
            if (rng.Chance(0.65f))
            {
                Level.DropGem(Position);
                Game.I.Notify($"采集矿脉：灰烬 +{embers}，并发现一枚宝石/符文。", KindColor);
            }
            else Game.I.Notify($"采集矿脉：灰烬 +{embers}。", KindColor);
        }
        else if (Kind == 1)
        {
            int embers = 14 + depth * 3;
            data.Embers += embers;
            Game.I.Notify($"采集灰烬结晶：灰烬 +{embers}。", KindColor);
        }
        else
        {
            if (data.Potions < SaveData.MaxPotions)
            {
                data.Potions++;
                Game.I.Notify("采集药草：获得 1 瓶药水。", KindColor);
            }
            else
            {
                data.Gold += 20;
                Game.I.Notify("采集药草：药水已满，折算为 20 金币。", KindColor);
            }
        }
        AudioManager.I?.PlaySfx("pickup", -8f, 0.08f);
        Level.SpawnParticles(Position + new Vector2(0, -8), 8, KindColor, 20f, 70f, 0.5f, 2f, -10f);
        _body?.QueueRedraw();
        _label?.QueueRedraw();
        if (_light != null) _light.Energy = 0f;
        Level.CheckRegionExploration(depth);
    }
}

/// <summary>
/// Sealed vault (depth 3+): guarded by the region's bounty champion. Opening it requires the key
/// dropped by that champion (RegionSave.ChampionDefeated); grants gold, embers, a potion and a
/// guaranteed rare-or-better item. Opened state persists in the region save.
/// </summary>
public partial class Vault : Node2D
{
    public Level Level;
    public int RegionDepth = -1;
    public bool Opened;

    private Sprite2D _sprite;
    private PointLight2D _light;
    private DrawNode _label;
    private float _t;
    private bool _lastKeyReady;

    private static VaultDef Def => DataRegistry.Vault ?? new VaultDef();
    private static Color VaultColor => Color.FromHtml(string.IsNullOrEmpty(Def.Color) ? "#ffd45a" : Def.Color);
    private static readonly Color LockedColor = new Color("#b08a5a");

    private int SaveDepth => RegionDepth > 0 ? RegionDepth : Level.Depth;

    /// <summary>Read-only check for the region champion's key without creating a save entry.</summary>
    public bool KeyReady
    {
        get
        {
            var states = Game.I?.Data?.RegionStates;
            return states != null && states.TryGetValue(SaveDepth, out var s) && s != null && s.ChampionDefeated;
        }
    }

    public bool Hit(Vector2 worldPos) => !Opened && (Position + new Vector2(0, -8)).DistanceTo(worldPos) < 22f;

    public override void _Ready()
    {
        _t = GD.Randf() * 8f;
        _lastKeyReady = KeyReady;
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex("props/chest.png"),
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 48, 48),
            Offset = new Vector2(0, -22),
            Scale = Vector2.One * 0.62f,
            Modulate = new Color(1.22f, 1.02f, 0.58f),
        };
        AddChild(_sprite);
        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            Color = VaultColor,
            Energy = 0.6f,
            TextureScale = 0.9f,
            Position = new Vector2(0, -14),
        };
        AddChild(_light);
        _label = new DrawNode { ZIndex = 3, OnDraw = DrawLabel };
        AddChild(_label);
    }

    private void DrawLabel(DrawNode d)
    {
        if (Opened) return;
        bool ready = KeyReady;
        string caption = ready ? $"{Def.Name}（点击开启）" : $"{Def.Name}（需击败本区悬赏精英）";
        UiKit.DrawText(d, caption, 0, -40, ready ? VaultColor : LockedColor, 10, outline: true, align: 1);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (_light != null && IsInstanceValid(_light))
            _light.Energy = Opened ? 0f : (KeyReady ? 0.62f + 0.16f * Mathf.Sin(_t * 4.6f) : 0.42f + 0.08f * Mathf.Sin(_t * 2.4f));
        if (!Opened)
        {
            bool ready = KeyReady;
            if (ready != _lastKeyReady)
            {
                _lastKeyReady = ready;
                _label?.QueueRedraw();
            }
        }
    }

    public void Open()
    {
        if (Opened || Level == null || Level.Map == null) return;
        var data = Game.I?.Data;
        if (data == null) return;
        var save = Level.Map.RegionSave(SaveDepth);
        if (!save.ChampionDefeated)
        {
            Game.I.Notify($"{Def.Name}被古老封印锁住——先击败本区悬赏精英取得密钥。", LockedColor);
            AudioManager.I?.PlaySfx("error", -6f);
            return;
        }
        Opened = true;
        save.VaultOpened = true;
        int depth = SaveDepth;
        var def = Def;
        int gold = def.Gold + depth * def.GoldPerDepth;
        int embers = def.Embers + depth * def.EmbersPerDepth;
        data.Gold += gold;
        data.Embers += embers;
        if (def.Potions > 0)
        {
            int add = def.Potions;
            int room = SaveData.MaxPotions - data.Potions;
            if (room > 0) { int take = Mathf.Min(room, add); data.Potions += take; add -= take; }
            if (add > 0) data.Gold += add * 20;
        }
        var rng = new Rng(Level.Seed * 59 + depth * 37 + 13);
        var drop = ItemGenerator.RandomDrop(depth + def.ItemIlvlBonus, rng, def.MagicFind, true, data.ClassId, true);
        if (drop != null && drop.RarityEnum < ItemRarity.Rare)
            drop = ItemGenerator.Create(drop.BaseId, drop.Ilvl, ItemRarity.Rare, rng);
        string extra = "";
        if (drop != null)
        {
            if (data.Inventory.Count < SaveData.InventorySize)
            {
                data.Inventory.Add(drop);
                Codex.OnItemObtained(drop);
                DropStats.OnItemObtained(drop, "vault");
                extra = $"，获得 {drop.DisplayName}";
            }
            else
            {
                Level.DropItem(Position + new Vector2(0, 22), drop);
                extra = $"，{drop.DisplayName} 已掉落在脚边";
            }
        }
        Achievements.OnEvent("vault_open");
        Game.I.Notify($"{def.Name}开启：金币 +{gold}、灰烬 +{embers}{extra}！", VaultColor);
        AudioManager.I?.PlaySfx("levelup", -4f, 0.05f);
        if (_sprite != null)
        {
            _sprite.RegionRect = new Rect2(48, 0, 48, 48);
            _sprite.Modulate = new Color(0.6f, 0.56f, 0.62f);
        }
        if (_light != null) _light.Energy = 0f;
        _label?.QueueRedraw();
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.3f, VaultColor, loop: true, fadeOut: 0.5f, endScale: 1.25f);
        Level.SpawnParticles(Position + new Vector2(0, -12), 20, VaultColor, 30f, 100f, 0.7f, 2f, -20f);
        Level.CheckRegionExploration(depth);
    }
}
