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

    private Sprite2D _icon, _beam;
    private DrawNode _label;
    private float _t;
    private bool _collected;
    private const int Cell = 24;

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
            Offset = new Vector2(0, -10),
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
            data.Gold += GoldAmount;
            AudioManager.I?.PlaySfx("gold", -7f, 0.1f);
            QueueFree();
        }
        else
        {
            if (data.Potions >= 9) return;
            _collected = true;
            data.Potions++;
            AudioManager.I?.PlaySfx("pickup", -7f, 0.12f);
            QueueFree();
        }
    }
}

/// <summary>Loot chest: click to open, drops gold, potion and two items.</summary>
public partial class Chest : Node2D
{
    public Level Level;
    public int LootIlvl = 1;
    public bool Opened;

    private Sprite2D _sprite;
    private DrawNode _label;

    public override void _Ready()
    {
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex("props/chest.png"),
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 24, 24),
            Offset = new Vector2(0, -12),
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
        _sprite.RegionRect = new Rect2(24, 0, 24, 24);
        _label.QueueRedraw();
        AudioManager.I?.PlaySfx("chest_open", -4f);
        var rng = Level.Rng;
        float mf = Game.I.Data.ComputeStats().MagicFind;
        Level.DropGold(Position, rng.Range(15, 35) * LootIlvl);
        Level.DropPotion(Position);
        for (int i = 0; i < 2; i++)
            Level.DropItem(Position, ItemGenerator.RandomDrop(LootIlvl + 1, rng, mf, false, Game.I?.Data?.ClassId));
        Game.I.Notify("你打开了宝箱。", UiKit.Gold);
    }
}

/// <summary>Stairs to the next floor (locked while the boss lives).</summary>
public partial class Stairs : Node2D
{
    public Level Level;
    private Sprite2D _sprite;
    private PointLight2D _light;
    private DrawNode _label;
    private float _t;

    public override void _Ready()
    {
        _sprite = new Sprite2D { Texture = UiKit.Tex("tiles/stairs.png") };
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

    private void DrawLabel(DrawNode d)
    {
        bool locked = Level.BossLock;
        UiKit.DrawText(d, locked ? "被封印的阶梯" : "下层入口", 0, -38, locked ? UiKit.Red : UiKit.Gold, 12, outline: true, align: 1);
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
        if (Level.BossLock && (int)(_t * 2f) % 2 == 0) _label.QueueRedraw();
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
            RegionRect = new Rect2(0, 0, 16, 32),
            Offset = new Vector2(0, -14),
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
        _sprite.RegionRect = new Rect2(f * 16, 0, 16, 32);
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
        _sprite = new Sprite2D { Texture = UiKit.Tex("props/altar.png"), Offset = new Vector2(0, -8) };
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
            RegionRect = new Rect2(0, 0, 16, 32),
            Offset = new Vector2(0, -14),
            Scale = new Vector2(1.5f, 1.35f),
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
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        int f = (int)(_t * 7f) % 4;
        if (_sprite != null) _sprite.RegionRect = new Rect2(f * 16, 0, 16, 32);
        if (_light != null) _light.Energy = 0.98f + 0.12f * Mathf.Sin(_t * 6.1f) + 0.06f * Mathf.Sin(_t * 11.7f);
        _emberTimer -= dt;
        if (_emberTimer <= 0f)
        {
            _emberTimer = 0.28f + GD.Randf() * 0.5f;
            Level?.Embers(Position + new Vector2(GD.Randf() * 10f - 5f, -24f), 1);
        }
    }
}
