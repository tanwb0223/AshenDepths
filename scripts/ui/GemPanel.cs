using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Gem / rune socketing window (D2-style sockets): choose an inventory item, add sockets
/// with embers &amp; gold, click an owned gem/rune to socket it, or pay gold to remove all.
/// </summary>
public partial class GemPanel : Control
{
    public Level Level;

    private readonly Rect2 _win = new(60, 12, 520, 336);
    private const int SlotSize = 26, Pitch = 28, InvCols = 8;
    private const int PageSize = 40;
    private int _page;
    private bool _hovPrev, _hovNext;
    private static Rect2 PageBar(Rect2 win) => new(win.End.X - 26 - 106, win.Position.Y + 7, 102, 15);
    private static readonly Vector2 GridOrigin = new(74, 48);
    private static readonly Rect2 AddSocketRect = new(310, 86, 128, 20);
    private static readonly Rect2 ClearRect = new(444, 86, 124, 20);

    private int _selected = -1;
    private int _hoverSlot = -1, _hoverGem = -1;
    private bool _hoverAdd, _hoverClear;
    private float _t;

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
    }

    public void Bind(Level level) { Level = level; }

    private Rect2 SlotRect(int local) => new(GridOrigin.X + (local % InvCols) * Pitch, GridOrigin.Y + (local / InvCols) * Pitch, SlotSize, SlotSize);
    // Two columns (2 x 5) for up to 10 socketables (gems + runes) so the panel never overflows.
    private Rect2 GemRect(int i) => new(310 + (i % 2) * 132, 142 + (i / 2) * 24, 126, 22);

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!Visible) return;
        var data = Game.I.Data;
        if (_selected >= data.Inventory.Count || (_selected >= 0 && data.Inventory[_selected] == null)) _selected = -1;
        Vector2 m = GetLocalMousePosition();
        int hs = -1, hg = -1;
        for (int l = 0; l < PageSize; l++)
        {
            int g = _page * PageSize + l;
            if (g < data.Inventory.Count && SlotRect(l).HasPoint(m)) hs = g;
        }
        _hovPrev = PanelKit.Pager.Prev(PageBar(_win)).HasPoint(m);
        _hovNext = PanelKit.Pager.Next(PageBar(_win)).HasPoint(m);
        for (int i = 0; i < DataRegistry.GemList.Count && i < 10; i++)
            if (GemRect(i).HasPoint(m)) hg = i;
        _hoverSlot = hs;
        _hoverGem = hg;
        _hoverAdd = AddSocketRect.HasPoint(m);
        _hoverClear = ClearRect.HasPoint(m);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.45f));
        PanelKit.DrawWindow(this, _win, "宝石 · 符文镶嵌");

        // ---- inventory grid (left, paged) ----
        for (int l = 0; l < PageSize; l++)
        {
            int g = _page * PageSize + l;
            var r = SlotRect(l);
            bool hover = _hoverSlot == g;
            bool sel = _selected == g;
            if (sel)
            {
                DrawRect(r.Grow(2), new Color(0.55f, 0.45f, 0.25f, 0.85f));
                DrawRect(r.Grow(1), new Color("#f2d16b"));
            }
            PanelKit.DrawSlot(this, r, hover || sel);
            if (g < data.Inventory.Count && data.Inventory[g] != null)
            {
                var it = data.Inventory[g];
                int idxIcon = it.IconIndex;
                DrawTextureRectRegion(UiKit.Tex("items/items.png"), new Rect2(r.Position.X + 1, r.Position.Y + 1, 24, 24), new Rect2((idxIcon % 4) * 48, (idxIcon / 4) * 48, 48, 48));
                if (it.SocketCount > 0)
                    UiKit.DrawText(this, $"{it.Socketed?.Count ?? 0}/{it.SocketCount}", r.Position.X + 24, r.Position.Y + 12, UiKit.Gold, 12, outline: true, align: 2);
            }
        }
        PanelKit.Pager.Draw(this, PageBar(_win), _page, SaveData.InventoryPages, _hovPrev, _hovNext);
        UiKit.DrawText(this, "金币 " + data.Gold + "   灰烬 " + data.Embers, 74, 30, UiKit.Gold, 12);

        // ---- selected item + sockets (right) ----
        float rx = 310;
        ItemInstance item = _selected >= 0 && _selected < data.Inventory.Count ? data.Inventory[_selected] : null;
        if (item == null)
        {
            UiKit.DrawText(this, "点击左侧物品选择装备", rx, 48, UiKit.Muted, 12);
            UiKit.DrawText(this, "先打孔，再点击下方宝石/符文镶嵌", rx, 63, UiKit.Muted, 12);
        }
        else
        {
            UiKit.DrawText(this, item.DisplayName, rx, 48, item.RarityColor, 12);
            UiKit.DrawText(this, $"{item.BaseName} · {ItemGenerator.RarityName(item.RarityEnum)} · 物品等级 {item.Ilvl}", rx, 62, UiKit.Muted, 12);
            string sock = item.SocketCount <= 0 ? "镶嵌孔：无（需先打孔）" : $"镶嵌孔：{item.Socketed?.Count ?? 0}/{item.SocketCount}";
            UiKit.DrawText(this, sock, rx, 77, item.SocketCount > 0 ? UiKit.TextCol : UiKit.Muted, 12);
            if (item.SocketCount > 0)
            {
                string names = "";
                for (int s = 0; s < item.SocketCount; s++)
                {
                    if (s > 0) names += "、";
                    if (s < (item.Socketed?.Count ?? 0))
                    {
                        var g = DataRegistry.Gem(item.Socketed[s]);
                        names += g != null ? g.Name : "?";
                    }
                    else names += "空";
                }
                UiKit.DrawText(this, names, rx, 110, new Color("#a0d0ff"), 12);
            }
        }

        // action buttons
        string addErr = Crafting.CannotAddSocket(item, data);
        var (addGold, addEmbers) = Crafting.SocketAddCost(item);
        bool canAdd = addErr == null;
        string addSub = item == null ? "" : (canAdd ? $"{addGold}金 {addEmbers}烬"
            : (item.SocketCount >= Crafting.SocketMaxFor(item.RarityEnum) ? "已满" : "材料不足"));
        DrawActionButton(AddSocketRect, "打孔", addSub, _hoverAdd && canAdd, canAdd);
        bool canClear = item != null && (item.Socketed?.Count ?? 0) > 0;
        DrawActionButton(ClearRect, "取出全部", canClear ? "15金/宝石" : "无宝石", _hoverClear && canClear, canClear);

        // ---- gem / rune list ----
        UiKit.DrawText(this, "宝石 / 符文（点击镶嵌到所选装备）", rx, 130, UiKit.Gold, 12);
        var gems = DataRegistry.GemList;
        for (int i = 0; i < gems.Count && i < 10; i++)
        {
            var gem = gems[i];
            var r = GemRect(i);
            int count = data.Gems != null && data.Gems.TryGetValue(gem.Id, out int c) ? c : 0;
            bool hover = _hoverGem == i;
            bool usable = count > 0 && item != null && item.SocketCount > 0 && (item.Socketed?.Count ?? 0) < item.SocketCount;
            DrawRect(r, hover ? new Color(0.16f, 0.14f, 0.25f, 0.95f) : new Color(0.07f, 0.06f, 0.12f, 0.8f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), new Color(0.24f, 0.21f, 0.35f, 0.8f));
            Color gc = Color.FromHtml(string.IsNullOrEmpty(gem.Color) ? "#ffffff" : gem.Color);
            DrawRect(new Rect2(r.Position.X + 4, r.Position.Y + 6, 10, 10), gc);
            DrawRect(new Rect2(r.Position.X + 4, r.Position.Y + 6, 10, 1), gc.Lightened(0.4f));
            UiKit.DrawText(this, gem.Name, r.Position.X + 18, r.Position.Y + 4, usable ? (hover ? Colors.White : UiKit.TextCol) : UiKit.Muted, 12);
            UiKit.DrawText(this, $"×{count}", r.Position.X + r.Size.X - 4, r.Position.Y + 4, count > 0 ? UiKit.Gold : UiKit.Muted, 12, false, 2);
        }
        // hovered gem description line (keeps the two-column list compact)
        string hoverDesc = "";
        if (_hoverGem >= 0 && _hoverGem < gems.Count && gems[_hoverGem] != null)
        {
            hoverDesc = gems[_hoverGem].Desc ?? "";
            if (Crafting.RuneUpgrades.TryGetValue(gems[_hoverGem].Id, out string nextRune)
                && DataRegistry.GemMap.TryGetValue(nextRune, out var nextDef))
            {
                int hc = data.Gems != null && data.Gems.TryGetValue(gems[_hoverGem].Id, out int have) ? have : 0;
                hoverDesc += hc >= 3 ? $"　Shift+点击：3 个 → {nextDef.Name}" : $"（3 个可升阶为 {nextDef.Name}）";
            }
        }
        UiKit.DrawText(this, hoverDesc, 310, _win.End.Y - 30, new Color("#a0c8ff"), 12);
        UiKit.DrawText(this, "左键镶嵌 · Shift+左键符文升阶(3→1) · G / Esc 关闭", 320, _win.End.Y - 16, UiKit.Muted, 12, false, 1);
    }

    private void DrawActionButton(Rect2 r, string title, string sub, bool hover, bool available)
    {
        DrawRect(r, hover ? new Color(0.17f, 0.15f, 0.26f, 0.95f) : new Color(0.07f, 0.06f, 0.12f, 0.85f));
        DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), available ? new Color(0.55f, 0.45f, 0.25f, 0.9f) : new Color(0.22f, 0.2f, 0.32f, 0.8f));
        UiKit.DrawText(this, title, r.Position.X + 6, r.Position.Y + 3, available ? (hover ? Colors.White : UiKit.Gold) : UiKit.Muted, 12);
        UiKit.DrawText(this, sub, r.Position.X + r.Size.X - 6, r.Position.Y + 3, available ? UiKit.Muted : new Color(0.4f, 0.37f, 0.45f), 12, false, 2);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            if (PanelKit.CloseRect(_win).HasPoint(mb.Position))
            {
                Game.I.Ui.CloseAllPanels();
                AcceptEvent();
                return;
            }
            var data = Game.I.Data;
            if (PanelKit.Pager.HandleClick(PageBar(_win), mb.Position, ref _page, SaveData.InventoryPages))
            {
                AudioManager.I?.PlaySfx("ui_click", -9f);
                QueueRedraw();
                AcceptEvent();
                return;
            }
            for (int l = 0; l < PageSize; l++)
            {
                int i = _page * PageSize + l;
                if (i < data.Inventory.Count && SlotRect(l).HasPoint(mb.Position))
                {
                    _selected = _selected == i ? -1 : i;
                    AudioManager.I?.PlaySfx("ui_click", -8f);
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
            }
            if (AddSocketRect.HasPoint(mb.Position))
            {
                if (Crafting.AddSocket(_selected, out string msg))
                {
                    Game.I.Notify(msg, UiKit.Gold);
                    AudioManager.I?.PlaySfx("equip", -6f);
                }
                else
                {
                    Game.I.Notify(msg, UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (ClearRect.HasPoint(mb.Position))
            {
                if (Crafting.ClearSockets(_selected, out string msg))
                {
                    Game.I.Notify(msg, UiKit.Gold);
                    AudioManager.I?.PlaySfx("gold", -6f);
                }
                else
                {
                    Game.I.Notify(msg, UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            var gems = DataRegistry.GemList;
            for (int i = 0; i < gems.Count && i < 10; i++)
            {
                if (!GemRect(i).HasPoint(mb.Position)) continue;
                if (mb.ShiftPressed)
                {
                    if (Crafting.UpgradeRune(gems[i].Id, out string umsg))
                    {
                        Game.I.Notify(umsg, UiKit.Gold);
                        AudioManager.I?.PlaySfx("equip", -6f);
                    }
                    else
                    {
                        Game.I.Notify(umsg, UiKit.Red);
                        AudioManager.I?.PlaySfx("error", -8f);
                    }
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
                if (Crafting.SocketGem(_selected, gems[i].Id, out string msg))
                {
                    Game.I.Notify(msg, UiKit.Gold);
                    AudioManager.I?.PlaySfx("equip", -6f);
                }
                else
                {
                    Game.I.Notify(msg, UiKit.Red);
                    AudioManager.I?.PlaySfx("error", -8f);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            AcceptEvent();
        }
    }
}
