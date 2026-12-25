using Godot;

namespace AshenDepths;

/// <summary>Inventory + equipment window (custom drawn).</summary>
public partial class InventoryPanel : Control
{
    public Level Level;

    private readonly Rect2 _win = new(100, 40, 440, 280);
    private const int SlotSize = 30, Pitch = 33;
    private const int InvCols = 8, InvRows = 5;
    private const int PageSize = InvCols * InvRows; // 40 slots per page
    private int _page;
    private static Rect2 PageBar(Rect2 win) => new(win.End.X - 26 - 106, win.Position.Y + 7, 102, 15);
    private Vector2 _gridOrigin = new(266, 72);
    private const int EquipX = 122, EquipY = 72, EquipPitchX = 40, EquipPitchY = 36;

    public static int DebugHoverInv = -1;
    public static int DebugHoverEquip = -1;
    public static Vector2? DebugMouse = null;
    private int _hoverInv = -1;
    private int _hoverEquip = -1;
    private bool _hoverClose, _hovPrev, _hovNext;
    private float _t;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
    }

    public void Bind(Level level) { Level = level; }

    private static Rect2 EquipRect(int i) => new(EquipX + (i % 2) * EquipPitchX, EquipY + (i / 2) * EquipPitchY, SlotSize, SlotSize);
    private Rect2 InvRect(int local) => new(_gridOrigin.X + (local % InvCols) * Pitch, _gridOrigin.Y + (local / InvCols) * Pitch, SlotSize, SlotSize);
    private Rect2 InvRectGlobal(int g) => InvRect(g - _page * PageSize);

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!Visible) return;
        Vector2 m = GetLocalMousePosition();
        int hi = -1, he = -1;
        bool hc = PanelKit.CloseRect(_win).HasPoint(m);
        var data = Game.I.Data;
        for (int l = 0; l < PageSize; l++)
        {
            int g = _page * PageSize + l;
            if (g < data.Inventory.Count && InvRect(l).HasPoint(m)) hi = g;
        }
        bool hovPrev = PanelKit.Pager.Prev(PageBar(_win)).HasPoint(m);
        bool hovNext = PanelKit.Pager.Next(PageBar(_win)).HasPoint(m);
        _hovPrev = hovPrev; _hovNext = hovNext;
        for (int i = 0; i < SaveData.EquipSlots.Length; i++)
            if (EquipRect(i).HasPoint(m)) he = i;
        if (DebugHoverInv >= 0) hi = DebugHoverInv;
        if (DebugHoverEquip >= 0) he = DebugHoverEquip;
        if (hi != _hoverInv || he != _hoverEquip || hc != _hoverClose)
        {
            _hoverInv = hi;
            _hoverEquip = he;
            _hoverClose = hc;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.42f));
        PanelKit.DrawWindow(this, _win, "背包与装备");

        // ---- equipment slots ----
        for (int i = 0; i < SaveData.EquipSlots.Length; i++)
        {
            string key = SaveData.EquipSlots[i];
            var r = EquipRect(i);
            PanelKit.DrawSlot(this, r, _hoverEquip == i);
            data.Equipment.TryGetValue(key, out var item);
            if (item != null)
            {
                PanelKit.DrawItemIcon(this, item, r);
            }
            else
            {
                UiKit.DrawText(this, SaveData.SlotNames[key], r.Position.X + r.Size.X / 2f, r.Position.Y + 9, new Color(0.45f, 0.42f, 0.55f, 0.9f), 12, false, 1);
            }
        }

        // ---- inventory grid (paged) ----
        for (int l = 0; l < PageSize; l++)
        {
            int g = _page * PageSize + l;
            var r = InvRect(l);
            PanelKit.DrawSlot(this, r, _hoverInv == g);
            if (g < data.Inventory.Count)
            {
                var item = data.Inventory[g];
                PanelKit.DrawItemIcon(this, item, r);
            }
        }
        PanelKit.Pager.Draw(this, PageBar(_win), _page, SaveData.InventoryPages, _hovPrev, _hovNext);

        // ---- footer ----
        var coinIdx = DataRegistry.IconIndex["gold"];
        DrawTextureRectRegion(UiKit.Tex("items/items.png"), new Rect2(266, 244, 16, 16), new Rect2((coinIdx % 4) * 48, (coinIdx / 4) * 48, 48, 48));
        UiKit.DrawText(this, data.Gold.ToString(), 286, 246, UiKit.Gold, 12);
        UiKit.DrawText(this, $"灰烬 {data.Embers}", 366, 246, new Color("#ffb070"), 12);
        UiKit.DrawText(this, $"{data.Inventory.Count}/{SaveData.InventorySize}", 528, 246, UiKit.Muted, 12, align: 2);
        UiKit.DrawText(this, "左键 装备/卸下 · 右键 丢弃 · Shift+右键 出售", 266, 266, UiKit.Muted, 12);
        UiKit.DrawText(this, "按 I / Esc 关闭", 122, 286, UiKit.Muted, 12);

        // ---- tooltip ----
        Vector2 m = DebugMouse ?? GetLocalMousePosition();
        if (_hoverInv >= 0 && _hoverInv < data.Inventory.Count)
        {
            var hovered = data.Inventory[_hoverInv];
            var tipRect = PanelKit.DrawTooltip(this, hovered, m, data.Level, false, true);
            PanelKit.DrawComparison(this, hovered, tipRect, data);
        }
        else if (_hoverEquip >= 0)
        {
            string key = SaveData.EquipSlots[_hoverEquip];
            if (data.Equipment.TryGetValue(key, out var item) && item != null)
                PanelKit.DrawTooltip(this, item, m, data.Level, true, data.Inventory.Count < SaveData.InventorySize);
        }
    }

    private void RefreshPlayer()
    {
        if (Level != null && IsInstanceValid(Level) && Level.Player != null && IsInstanceValid(Level.Player))
            Level.Player.RecalcStats(false);
        Story.OnEquipChanged();
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.Left) OnLeft(mb.Position);
            else if (mb.ButtonIndex == MouseButton.Right) OnRight(mb.Position, mb.ShiftPressed);
            AcceptEvent();
        }
    }

    private void OnLeft(Vector2 pos)
    {
        var data = Game.I.Data;
        if (PanelKit.CloseRect(_win).HasPoint(pos))
        {
            Game.I.Ui.CloseAllPanels();
            return;
        }
        if (PanelKit.Pager.HandleClick(PageBar(_win), pos, ref _page, SaveData.InventoryPages))
        {
            _hoverInv = -1;
            AudioManager.I?.PlaySfx("ui_click", -9f);
            QueueRedraw();
            return;
        }
        for (int i = 0; i < SaveData.EquipSlots.Length; i++)
        {
            if (!EquipRect(i).HasPoint(pos)) continue;
            string key = SaveData.EquipSlots[i];
            if (data.Equipment.TryGetValue(key, out var eq) && eq != null)
            {
                if (data.Unequip(key) != null)
                {
                    AudioManager.I?.PlaySfx("equip", -5f);
                    RefreshPlayer();
                }
                else
                {
                    Game.I.Notify("背包已满！", UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                }
            }
            return;
        }
        for (int l = 0; l < PageSize; l++)
        {
            int i = _page * PageSize + l;
            if (i >= data.Inventory.Count || !InvRect(l).HasPoint(pos)) continue;
            var item = data.Inventory[i];
            if (!data.CanEquip(item))
            {
                Game.I.Notify(data.EquipBlockReason(item) ?? "无法装备", UiKit.Red);
                AudioManager.I?.PlaySfx("error", -8f);
                return;
            }
            if (data.EquipFromInventory(item))
            {
                AudioManager.I?.PlaySfx("equip", -5f);
                RefreshPlayer();
            }
            else
            {
                Game.I.Notify("背包已满！", UiKit.Red);
                AudioManager.I?.PlaySfx("error", -8f);
            }
            return;
        }
    }

    private void OnRight(Vector2 pos, bool shift)
    {
        var data = Game.I.Data;
        for (int l = 0; l < PageSize; l++)
        {
            int i = _page * PageSize + l;
            if (i >= data.Inventory.Count || !InvRect(l).HasPoint(pos)) continue;
            var item = data.Inventory[i];
            if (shift)
            {
                int price = item.SellPrice;
                data.Inventory.RemoveAt(i);
                data.Gold += price;
                Game.I.Notify($"出售 {item.DisplayName}，获得 {price} 金币。", UiKit.Gold);
                AudioManager.I?.PlaySfx("gold", -6f, 0.1f);
                _hoverInv = -1;
                QueueRedraw();
                return;
            }
            if (Level != null && IsInstanceValid(Level) && Level.Player != null)
            {
                data.Inventory.RemoveAt(i);
                Vector2 dropPos = Level.Player.Position + Level.Player.Facing * 22f;
                Level.DropItem(dropPos, item);
                AudioManager.I?.PlaySfx("pickup", -10f, 0.2f);
                _hoverInv = -1;
                Story.OnEquipChanged();
                QueueRedraw();
            }
            return;
        }
    }
}
