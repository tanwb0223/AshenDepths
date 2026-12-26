using Godot;

namespace AshenDepths;

/// <summary>Offering altar window: spend gold on healing, potions and random magic gear.</summary>
public partial class AltarPanel : Control
{
    public Level Level;

    private readonly Rect2 _win = new(170, 58, 300, 244);
    private readonly Rect2[] _rows = new Rect2[3];
    private int _hover = -1;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 3; i++)
            _rows[i] = new Rect2(_win.Position.X + 14, _win.Position.Y + 66 + i * 48, _win.Size.X - 28, 42);
    }

    public void Bind(Level level) { Level = level; }

    private static int CostHeal => 20 + Game.I.Data.Depth * 5;
    private const int CostPotion = 30;
    private static int CostItem => 90 + Game.I.Data.Depth * 10;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int h = -1;
        for (int i = 0; i < 3; i++)
            if (_rows[i].HasPoint(m)) h = i;
        _hover = h;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.45f));
        PanelKit.DrawWindow(this, _win, "供奉祭坛");

        UiKit.DrawText(this, $"持有金币：{data.Gold}", 184, 86, UiKit.Gold, 12);

        string[] titles = { "恢复生命与法力", "补充生命药水", "祈求一件魔法装备" };
        string[] descs = { "让祭坛的余火治愈你的伤口", $"获得 1 瓶生命药水（上限 {SaveData.MaxPotions}）", "随机获得一件魔法或稀有装备" };
        int[] costs = { CostHeal, CostPotion, CostItem };
        string[] costTexts = { $"{CostHeal} 金币", $"{CostPotion} 金币", $"{CostItem} 金币" };

        for (int i = 0; i < 3; i++)
        {
            var r = _rows[i];
            bool hover = _hover == i;
            bool afford = data.Gold >= costs[i];
            DrawRect(r, hover ? new Color(0.16f, 0.14f, 0.25f, 0.95f) : new Color(0.07f, 0.06f, 0.12f, 0.85f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), hover ? new Color(0.55f, 0.45f, 0.25f, 0.9f) : new Color(0.22f, 0.2f, 0.32f, 0.8f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y + r.Size.Y - 1, r.Size.X, 1), new Color(0.1f, 0.09f, 0.15f, 0.9f));
            UiKit.DrawText(this, titles[i], r.Position.X + 8, r.Position.Y + 5, hover ? Colors.White : UiKit.Gold, 12);
            UiKit.DrawText(this, descs[i], r.Position.X + 8, r.Position.Y + 21, UiKit.Muted, 12);
            UiKit.DrawText(this, costTexts[i], r.Position.X + r.Size.X - 8, r.Position.Y + 5, afford ? UiKit.Gold : UiKit.Red, 12, false, 2);
        }

        UiKit.DrawText(this, "左键 选择 · Esc 关闭", 320, 268, UiKit.Muted, 12, false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (PanelKit.CloseRect(_win).HasPoint(mb.Position))
            {
                Game.I.Ui.CloseAllPanels();
                AcceptEvent();
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                if (_rows[i].HasPoint(mb.Position))
                {
                    TryBuy(i);
                    break;
                }
            }
            AcceptEvent();
        }
    }

    private void TryBuy(int index)
    {
        var data = Game.I.Data;
        var level = Level != null && IsInstanceValid(Level) ? Level : Game.I.Level;
        var player = level != null && IsInstanceValid(level) ? level.Player : null;
        if (player == null || !IsInstanceValid(player) || player.Dead) return;

        switch (index)
        {
            case 0:
            {
                if (player.Hp >= player.MaxHp - 0.5f && player.Mp >= player.MaxMp - 0.5f)
                {
                    Game.I.Notify("状态已满，无需治疗。", UiKit.Muted);
                    return;
                }
                if (data.Gold < CostHeal)
                {
                    Game.I.Notify("金币不足。", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                    return;
                }
                data.Gold -= CostHeal;
                player.Hp = player.MaxHp;
                player.Mp = player.MaxMp;
                player.ClearStatuses();
                AudioManager.I?.PlaySfx("levelup", -8f, 0.05f);
                level.SpawnFx("fx/ring.png", player.Position + new Vector2(0, -10), 1, 1, 1f, 0f, 0.25f, new Color("#7ae06a"), loop: true, fadeOut: 0.6f, endScale: 1.1f);
                level.SpawnParticles(player.Position + new Vector2(0, -12), 12, new Color("#7ae06a"), 20f, 70f, 0.7f, 2f, -50f);
                level.FloatingText(player.Position + new Vector2(0, -36), "完全恢复", UiKit.Green, 12);
                Game.I.Notify("祭坛的余火治愈了你。", UiKit.Green);
                break;
            }
            case 1:
            {
                if (data.Potions >= SaveData.MaxPotions)
                {
                    Game.I.Notify("药水已达上限。", UiKit.Muted);
                    return;
                }
                if (data.Gold < CostPotion)
                {
                    Game.I.Notify("金币不足。", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                    return;
                }
                data.Gold -= CostPotion;
                data.Potions++;
                AudioManager.I?.PlaySfx("pickup", -6f);
                Game.I.Notify("获得 1 瓶生命药水。", UiKit.Gold);
                break;
            }
            case 2:
            {
                if (data.Inventory.Count >= SaveData.InventorySize)
                {
                    Game.I.Notify("背包已满！", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                    return;
                }
                if (data.Gold < CostItem)
                {
                    Game.I.Notify("金币不足。", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                    return;
                }
                data.Gold -= CostItem;
                var rng = new Rng((int)(GD.Randi() & 0x7fffffff));
                ItemInstance item = null;
                for (int k = 0; k < 10; k++)
                {
                    item = ItemGenerator.RandomDrop(data.Depth + 1, rng, 100f, false, data.ClassId);
                    if (item.RarityEnum >= ItemRarity.Magic) break;
                }
                if (item.RarityEnum < ItemRarity.Magic) item = ItemGenerator.Create(ItemGenerator.RandomBase(data.Depth + 1, rng), data.Depth + 1, ItemRarity.Magic, rng);
                data.Inventory.Add(item);
                Codex.OnItemObtained(item);
                DropStats.OnItemObtained(item, "altar");
                AudioManager.I?.PlaySfx("chest_open", -6f);
                Game.I.Notify($"祭坛赐予：{item.DisplayName}（{item.BaseName}）", item.RarityColor);
                if (level != null && IsInstanceValid(level))
                    level.SpawnFx("fx/ring.png", player.Position + new Vector2(0, -30), 1, 1, 1f, 0f, 0.2f, item.RarityColor, loop: true, fadeOut: 0.6f, endScale: 0.9f);
                break;
            }
        }
        QueueRedraw();
    }
}
