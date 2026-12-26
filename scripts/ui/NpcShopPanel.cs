using Godot;

namespace AshenDepths;

/// <summary>NPC shop (Pip): 4 fixed rows from data/story.json shops, gold checks, refresh.</summary>
public partial class NpcShopPanel : Control
{
    private static readonly Rect2 Win = new(150, 56, 340, 248);
    private const int RowH = 36;
    private static readonly Rect2 RowArea = new(160, 98, 320, 160);

    public Level Level;
    private ShopDef _shop;
    private string _shopId = "";
    private int _hoverRow = -1;
    private bool _hoverRefresh;
    private Rng _rng = new Rng(1);
    private ItemInstance[] _offers = System.Array.Empty<ItemInstance>();
    private int _refreshCount;

    /// <summary>Item currently offered by a shop row (null for non-item rows).</summary>
    public ItemInstance DebugOffer(int i) => i >= 0 && i < _offers.Length ? _offers[i] : null;
    public int RefreshCount => _refreshCount;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    public void Bind(Level level) { Level = level; }

    public void Open(string npcId)
    {
        _shopId = npcId ?? "";
        _shop = null;
        if (DataRegistry.StoryData.Shops != null) DataRegistry.StoryData.Shops.TryGetValue(_shopId, out _shop);
        if (_shop == null) _shop = DataRegistry.StoryData.Shops != null && DataRegistry.StoryData.Shops.ContainsKey("pip") ? DataRegistry.StoryData.Shops["pip"] : null;
        _hoverRow = -1;
        _hoverRefresh = false;
        _refreshCount = 0;
        _rng = new Rng((int)(GD.Randi() & 0x7fffffff));
        RollOffers();
        QueueRedraw();
    }

    private static bool IsItemRow(ShopItemDef it) => it != null && (string.IsNullOrEmpty(it.Kind) || it.Kind == "item");

    /// <summary>Rolls the concrete item behind every random-gear shop row (shown to the player, re-rolled by refresh).</summary>
    private void RollOffers()
    {
        int n = _shop?.Items?.Count ?? 0;
        if (_offers.Length != n) _offers = new ItemInstance[n];
        var data = Game.I?.Data;
        int depth = Mathf.Max(1, data?.Depth ?? 1);
        for (int i = 0; i < n; i++)
        {
            var it = _shop.Items[i];
            if (!IsItemRow(it)) { _offers[i] = null; continue; }
            _offers[i] = RollOffer(it, depth);
        }
    }

    private ItemInstance RollOffer(ShopItemDef it, int depth)
    {
        int ilvl = Mathf.Max(1, depth + it.DepthOffset);
        var rarity = it.Rarity == "rare" ? ItemRarity.Rare : it.Rarity == "magic" ? ItemRarity.Magic : ItemRarity.Magic;
        return ItemGenerator.Create(ItemGenerator.RandomBase(ilvl, _rng), ilvl, rarity, _rng);
    }

    private Rect2 RowRect(int i) => new(RowArea.Position.X, RowArea.Position.Y + i * RowH, RowArea.Size.X, RowH - 4);
    private static Rect2 RefreshRect => new(Win.Position.X + Win.Size.X - 78, Win.End.Y - 26, 68, 20);

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hov = -1;
        if (_shop?.Items != null)
            for (int i = 0; i < _shop.Items.Count; i++)
                if (RowRect(i).HasPoint(m)) hov = i;
        _hoverRow = hov;
        _hoverRefresh = RefreshRect.HasPoint(m);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible || _shop == null) return;
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.45f));
        PanelKit.DrawWindow(this, Win, _shop.Name ?? "货摊");
        UiKit.DrawText(this, $"金币 {data.Gold}  背包 {data.Inventory.Count}/{SaveData.InventorySize}  药水 {data.Potions}/{SaveData.MaxPotions}", Win.Position.X + 12, 82, UiKit.Gold, 12);

        for (int i = 0; i < _shop.Items.Count; i++)
        {
            var it = _shop.Items[i];
            var r = RowRect(i);
            bool hov = _hoverRow == i;
            DrawRect(r, hov ? new Color(0.16f, 0.14f, 0.25f, 0.95f) : new Color(0.07f, 0.06f, 0.12f, 0.85f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), hov ? new Color(0.55f, 0.45f, 0.25f, 0.9f) : new Color(0.22f, 0.2f, 0.32f, 0.8f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y + r.Size.Y - 1, r.Size.X, 1), new Color(0.1f, 0.09f, 0.15f, 0.9f));
            UiKit.DrawText(this, it.Name, r.Position.X + 8, r.Position.Y + 3, hov ? Colors.White : UiKit.Gold, 12);
            var offer = i < _offers.Length ? _offers[i] : null;
            if (offer != null)
                UiKit.DrawText(this, Hud.FitText($"获得：{offer.BaseName}（{ItemGenerator.RarityName(offer.RarityEnum)}）", 12, 214), r.Position.X + 8, r.Position.Y + 17, offer.RarityColor, 12);
            else
                UiKit.DrawText(this, it.Desc ?? "", r.Position.X + 8, r.Position.Y + 17, UiKit.Muted, 12);
            Color pc = data.Gold >= it.Price ? UiKit.Gold : UiKit.Red;
            UiKit.DrawText(this, $"{it.Price} 金", r.Position.X + r.Size.X - 8, r.Position.Y + 3, pc, 12, false, 2);
            UiKit.DrawText(this, "点击购买", r.Position.X + r.Size.X - 8, r.Position.Y + 17, hov ? new Color("#e8e0cc") : new Color(0.45f, 0.42f, 0.52f), 12, false, 2);
        }

        // refresh button
        int refreshCost = _shop.RefreshCost > 0 ? _shop.RefreshCost : 25;
        var rr = RefreshRect;
        UiKit.DrawBox(this, _hoverRefresh ? "ui/button_hover.png" : "ui/button.png", rr, 8);
        UiKit.DrawText(this, $"刷新 {refreshCost}金", rr.Position.X + rr.Size.X / 2f, rr.Position.Y + 4, _hoverRefresh ? new Color("#fff2c0") : new Color("#e8e0cc"), 12, false, 1);

        UiKit.DrawText(this, "点击购买 · Esc 关闭", 320, Win.End.Y - 16, UiKit.Muted, 12, false, 1);
    }

    private void Buy(ShopItemDef it)
    {
        var data = Game.I.Data;
        if (it == null || data == null) return;
        if (data.Gold < it.Price)
        {
            Game.I.Notify("金币不足", UiKit.Red);
            AudioManager.I?.PlaySfx("error", -8f);
            return;
        }
        switch (it.Kind)
        {
            case "potion":
                if (data.Potions >= SaveData.MaxPotions) { Game.I.Notify("药水已满", UiKit.Red); AudioManager.I?.PlaySfx("error", -8f); return; }
                data.Gold -= it.Price;
                data.Potions++;
                Game.I.Notify($"购买：{it.Name}（-{it.Price} 金）", UiKit.Gold);
                AudioManager.I?.PlaySfx("pickup", -7f, 0.05f);
                break;
            case "embers":
                data.Gold -= it.Price;
                data.Embers += it.Amount > 0 ? it.Amount : 25;
                Game.I.Notify($"购买：{it.Name}（-{it.Price} 金）", UiKit.Gold);
                AudioManager.I?.PlaySfx("gold", -7f, 0.05f);
                break;
            default:
            {
                if (data.Inventory.Count >= SaveData.InventorySize) { Game.I.Notify("背包已满", UiKit.Red); AudioManager.I?.PlaySfx("error", -8f); return; }
                int idx = _shop.Items.IndexOf(it);
                ItemInstance item = idx >= 0 && idx < _offers.Length ? _offers[idx] : null;
                if (item == null)
                {
                    int ilvl = Mathf.Max(1, data.Depth + it.DepthOffset);
                    var rarity = it.Rarity == "rare" ? ItemRarity.Rare : it.Rarity == "magic" ? ItemRarity.Magic : ItemRarity.Magic;
                    item = ItemGenerator.Create(ItemGenerator.RandomBase(ilvl, _rng), ilvl, rarity, _rng);
                }
                data.Gold -= it.Price;
                data.Inventory.Add(item);
                Codex.OnItemObtained(item);
                DropStats.OnItemObtained(item, "shop");
                Game.I.Notify($"购买：{item.DisplayName}（-{it.Price} 金）", item.RarityColor);
                AudioManager.I?.PlaySfx("pickup", -7f, 0.05f);
                // the bought row restocks with a fresh item so the shelf is never sold out
                if (idx >= 0 && idx < _offers.Length && IsItemRow(it)) _offers[idx] = RollOffer(it, Mathf.Max(1, data.Depth));
                break;
            }
        }
        Story.OnShopBuy(_shopId);
        QueueRedraw();
    }

    private void Refresh()
    {
        var data = Game.I.Data;
        int cost = _shop.RefreshCost > 0 ? _shop.RefreshCost : 25;
        if (data.Gold < cost)
        {
            Game.I.Notify("金币不足", UiKit.Red);
            AudioManager.I?.PlaySfx("error", -8f);
            return;
        }
        data.Gold -= cost;
        _refreshCount++;
        RollOffers();
        Game.I.Notify($"刷新了货摊（-{cost} 金）", UiKit.Muted);
        AudioManager.I?.PlaySfx("ui_click", -8f, 0.03f);
        QueueRedraw();
    }

    /// <summary>Dev/test hook: triggers the refresh button logic (same path as a click).</summary>
    public void DebugRefresh() => Refresh();

    /// <summary>Dev/test hook: buys the row at index i (same path as a click).</summary>
    public void DebugBuy(int i)
    {
        if (_shop?.Items == null || i < 0 || i >= _shop.Items.Count) return;
        Buy(_shop.Items[i]);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible || _shop == null) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (PanelKit.CloseRect(Win).HasPoint(mb.Position)) { Close(); AcceptEvent(); return; }
            if (RefreshRect.HasPoint(mb.Position)) { Refresh(); AcceptEvent(); return; }
            for (int i = 0; i < _shop.Items.Count; i++)
            {
                if (RowRect(i).HasPoint(mb.Position)) { Buy(_shop.Items[i]); AcceptEvent(); return; }
            }
            AcceptEvent();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo && (k.PhysicalKeycode == Key.Escape || k.Keycode == Key.Escape))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        AudioManager.I?.PlaySfx("ui_click", -10f, 0.03f);
        if (IsInsideTree()) GetTree().Paused = false;
    }
}
