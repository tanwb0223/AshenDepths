using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Forge / crafting window (Horadric Cube style): salvage items into embers, upgrade rarity,
/// reroll affixes, forge uniques and run cube recipes.
/// </summary>
public partial class CraftPanel : Control
{
    public Level Level;

    private readonly Rect2 _win = new(56, 12, 528, 336);
    private const int SlotSize = 26, Pitch = 28, InvCols = 8;
    private const int PageSize = 40;
    private int _page;
    private bool _hovPrev, _hovNext;
    private static Rect2 PageBar(Rect2 win) => new(win.End.X - 26 - 106, win.Position.Y + 7, 102, 15);
    private static readonly Vector2 GridOrigin = new(72, 48);
    private static readonly Rect2[] ActionRects = BuildActionRects();
    private static readonly Rect2[] RecipeRects = BuildRecipeRects();

    private int _selected = -1;
    private int _hoverSlot = -1, _hoverAction = -1, _hoverRecipe = -1;
    private float _t;

    private static Rect2[] BuildActionRects()
    {
        var arr = new Rect2[5];
        for (int i = 0; i < 5; i++) arr[i] = new Rect2(306, 150 + i * 31, 266, 30);
        return arr;
    }

    private static Rect2[] BuildRecipeRects()
    {
        var arr = new Rect2[7];
        for (int i = 0; i < 7; i++) arr[i] = new Rect2(72, 204 + i * 17, 224, 16);
        return arr;
    }

    public void Build()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Size = new Vector2(640, 360);
        ProcessMode = ProcessModeEnum.Always;
    }

    public void Bind(Level level) { Level = level; }

    private Rect2 SlotRect(int local) => new(GridOrigin.X + (local % InvCols) * Pitch, GridOrigin.Y + (local / InvCols) * Pitch, SlotSize, SlotSize);

    private int RecipeCount => Mathf.Min(DataRegistry.Crafting.CubeRecipes.Count, RecipeRects.Length);

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (!Visible) return;
        var data = Game.I.Data;
        if (_selected >= data.Inventory.Count) _selected = -1;

        Vector2 m = GetLocalMousePosition();
        int hs = -1, ha = -1, hr = -1;
        for (int l = 0; l < PageSize; l++)
        {
            int g = _page * PageSize + l;
            if (g < data.Inventory.Count && SlotRect(l).HasPoint(m)) hs = g;
        }
        _hovPrev = PanelKit.Pager.Prev(PageBar(_win)).HasPoint(m);
        _hovNext = PanelKit.Pager.Next(PageBar(_win)).HasPoint(m);
        for (int i = 0; i < ActionRects.Length; i++)
            if (ActionRects[i].HasPoint(m)) ha = i;
        for (int i = 0; i < RecipeCount; i++)
            if (RecipeRects[i].HasPoint(m)) hr = i;
        if (hs != _hoverSlot || ha != _hoverAction || hr != _hoverRecipe)
        {
            _hoverSlot = hs;
            _hoverAction = ha;
            _hoverRecipe = hr;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var data = Game.I.Data;
        DrawRect(new Rect2(0, 0, 640, 360), new Color(0.02f, 0.01f, 0.04f, 0.45f));
        PanelKit.DrawWindow(this, _win, "锻造 · 赫拉迪姆方块");

        // ---- inventory grid (paged) ----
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
                PanelKit.DrawItemIcon(this, data.Inventory[g], new Rect2(r.Position, new Vector2(24, 24)));
        }
        PanelKit.Pager.Draw(this, PageBar(_win), _page, SaveData.InventoryPages, _hovPrev, _hovNext);

        // ---- cube recipes (bottom-left) ----
        UiKit.DrawText(this, "方块配方（消耗物品）", 72, 192, UiKit.Gold, 12);
        var recipes = DataRegistry.Crafting.CubeRecipes;
        for (int i = 0; i < RecipeCount; i++)
        {
            var def = recipes[i];
            var r = RecipeRects[i];
            bool can = Crafting.TryFindCubeMatch(def, out _, out _, out _);
            bool hover = _hoverRecipe == i && can;
            DrawRect(r, hover ? new Color(0.16f, 0.14f, 0.25f, 0.95f) : new Color(0.07f, 0.06f, 0.12f, 0.8f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), can ? new Color(0.5f, 0.42f, 0.25f, 0.8f) : new Color(0.2f, 0.18f, 0.28f, 0.8f));
            UiKit.DrawText(this, def.Name, r.Position.X + 5, r.Position.Y + 4, can ? (hover ? Colors.White : UiKit.TextCol) : UiKit.Muted, 12);
            string status = Crafting.RecipeStatus(def);
            Color sc = can ? UiKit.Green : UiKit.Muted;
            UiKit.DrawText(this, can ? "可合成" : status, r.Position.X + r.Size.X - 5, r.Position.Y + 4, sc, 12, false, 2);
        }

        // ---- right column: selected item ----
        float rx = 306;
        UiKit.DrawText(this, $"灰烬 {data.Embers}   金币 {data.Gold}", rx, 40, UiKit.Gold, 12);
        ItemInstance item = _selected >= 0 && _selected < data.Inventory.Count ? data.Inventory[_selected] : null;
        if (item == null)
        {
            UiKit.DrawText(this, "点击左侧物品进行选择", rx, 68, UiKit.Muted, 12);
            UiKit.DrawText(this, "分解可得灰烬，用于升级/重铸/熔铸", rx, 84, UiKit.Muted, 12);
        }
        else
        {
            UiKit.DrawText(this, item.DisplayName, rx, 58, item.RarityColor, 12);
            UiKit.DrawText(this, $"{item.BaseName} · {ItemGenerator.RarityName(item.RarityEnum)} · 物品等级 {item.Ilvl}", rx, 72, UiKit.Muted, 12);
            int yy = 88;
            var mods = ItemGenerator.OrderedMods(ItemGenerator.CombinedMods(item));
            for (int k = 0; k < mods.Count && k < 5; k++)
            {
                UiKit.DrawText(this, ItemGenerator.FormatMod(mods[k].Key, mods[k].Value), rx, yy, new Color("#8ab0ff"), 12);
                yy += 12;
            }
            if (mods.Count > 5) UiKit.DrawText(this, $"…… 共 {mods.Count} 项属性", rx, yy, UiKit.Muted, 12);
        }

        // ---- action rows ----
        for (int i = 0; i < ActionRects.Length; i++)
        {
            var action = (CraftAction)i;
            var r = ActionRects[i];
            string err = Crafting.CannotApply(action, item, data);
            bool can = err == null;
            bool hover = _hoverAction == i && can;
            DrawRect(r, hover ? new Color(0.17f, 0.15f, 0.26f, 0.95f) : new Color(0.07f, 0.06f, 0.12f, 0.85f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y, r.Size.X, 1), can ? new Color(0.55f, 0.45f, 0.25f, 0.9f) : new Color(0.22f, 0.2f, 0.32f, 0.8f));
            DrawRect(new Rect2(r.Position.X, r.Position.Y + r.Size.Y - 1, r.Size.X, 1), new Color(0.1f, 0.09f, 0.15f, 0.9f));

            string title = Crafting.ActionName(action);
            string right = "";
            string sub;
            if (action == CraftAction.Salvage)
            {
                if (item != null) right = $"+{Crafting.SalvageValue(item)} 烬";
                sub = err ?? "将物品分解为灰烬";
            }
            else
            {
                if (item != null)
                {
                    var (g, e) = Crafting.Cost(action, item);
                    right = $"{g}金 · {e}烬";
                }
                if (action == CraftAction.Upgrade)
                    sub = err ?? (item != null && item.RarityEnum == ItemRarity.Normal ? "普通 → 魔法（重掷词缀）" : "魔法 → 稀有（重掷词缀）");
                else if (action == CraftAction.Reroll)
                    sub = err ?? "随机重置该装备的全部词缀";
                else if (action == CraftAction.Enhance)
                    sub = err ?? "上限 +5 · 武器伤害/法强，防具防御/生命";
                else
                    sub = err ?? "底材转化为对应独特装备";
            }
            UiKit.DrawText(this, title, r.Position.X + 8, r.Position.Y + 3, can ? (hover ? Colors.White : UiKit.Gold) : UiKit.Muted, 12);
            if (right != "")
                UiKit.DrawText(this, right, r.Position.X + r.Size.X - 8, r.Position.Y + 3, can ? UiKit.TextCol : UiKit.Muted, 12, false, 2);
            UiKit.DrawText(this, sub, r.Position.X + 8, r.Position.Y + 17, can ? UiKit.Muted : UiKit.Red, 12);
        }

        UiKit.DrawText(this, "左键选择/执行 · F 或 Esc 关闭", 320, _win.End.Y - 16, UiKit.Muted, 12, false, 1);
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
            for (int i = 0; i < ActionRects.Length; i++)
            {
                if (ActionRects[i].HasPoint(mb.Position))
                {
                    ExecuteAction((CraftAction)i);
                    AcceptEvent();
                    return;
                }
            }
            var recipes = DataRegistry.Crafting.CubeRecipes;
            for (int i = 0; i < RecipeCount; i++)
            {
                if (RecipeRects[i].HasPoint(mb.Position))
                {
                    var rng = new Rng((int)(GD.Randi() & 0x7fffffff));
                    if (Crafting.ApplyCube(recipes[i], rng, out string msg))
                    {
                        Game.I.Notify(msg, UiKit.Gold);
                        AudioManager.I?.PlaySfx("chest_open", -6f);
                    }
                    else
                    {
                        Game.I.Notify(msg, UiKit.Red);
                        AudioManager.I?.PlaySfx("error", -8f);
                    }
                    _selected = -1;
                    QueueRedraw();
                    AcceptEvent();
                    return;
                }
            }
        }
    }

    private void ExecuteAction(CraftAction action)
    {
        var rng = new Rng((int)(GD.Randi() & 0x7fffffff));
        if (Crafting.Apply(action, _selected, rng, out string msg))
        {
            Game.I.Notify(msg, UiKit.Gold);
            AudioManager.I?.PlaySfx(action == CraftAction.Salvage ? "gold" : "equip", -6f);
            if (action == CraftAction.Salvage) _selected = -1;
        }
        else
        {
            Game.I.Notify(msg, UiKit.Red);
            AudioManager.I?.PlaySfx("error", -8f);
        }
        QueueRedraw();
    }
}
