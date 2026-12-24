using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>合成动作类型（参考暗黑2 赫拉迪姆方块与手工合成）。</summary>
public enum CraftAction { Salvage = 0, Upgrade = 1, Reroll = 2, ForgeUnique = 3 }

/// <summary>
/// Equipment crafting / synthesis based on Diablo 2's Horadric Cube:
///  - 分解 (Salvage): break an item down into 灰烬 (Embers).
///  - 升级稀有度 (Upgrade): Normal → Magic → Rare (cost gold + embers).
///  - 重铸词缀 (Reroll): re-roll affixes of a Magic/Rare item (like 3 Perfect Gems + Magic Item recipe).
///  - 熔铸独特 (Forge Unique): turn a base item into its unique counterpart.
///  - 方块配方 (Cube recipes): consume multiple items (e.g. 3 Rare Rings → Unique Ring).
/// </summary>
public static class Crafting
{
    private static CraftingDefs Defs => DataRegistry.Crafting;

    public static string ActionName(CraftAction a) => a switch
    {
        CraftAction.Salvage => "分解",
        CraftAction.Upgrade => "提升稀有度",
        CraftAction.Reroll => "重铸词缀",
        CraftAction.ForgeUnique => "熔铸独特",
        _ => "",
    };

    private static CraftCostDef CostDef(CraftAction a, ItemInstance item)
    {
        switch (a)
        {
            case CraftAction.Upgrade:
                return item != null && item.RarityEnum == ItemRarity.Normal ? Defs.UpgradeMagic : Defs.UpgradeRare;
            case CraftAction.Reroll: return Defs.Reroll;
            case CraftAction.ForgeUnique: return Defs.ForgeUnique;
            default: return null;
        }
    }

    public static int SalvageValue(ItemInstance item)
    {
        if (item == null) return 0;
        int baseVal = 1;
        if (Defs.Salvage != null && Defs.Salvage.TryGetValue(item.Rarity ?? "normal", out int v)) baseVal = v;
        return Math.Max(1, baseVal + (int)MathF.Floor(Math.Max(0, item.Ilvl - 1) * Defs.SalvagePerIlvl));
    }

    public static (int gold, int embers) Cost(CraftAction action, ItemInstance item)
    {
        var c = CostDef(action, item);
        if (c == null) return (0, 0);
        int extra = Math.Max(0, (item?.Ilvl ?? 1) - 1);
        return (Math.Max(0, c.Gold + extra * c.GoldPerIlvl), Math.Max(0, c.Embers + extra * c.EmbersPerIlvl));
    }

    /// <summary>Reason text if the action cannot be applied, otherwise null.</summary>
    public static string CannotApply(CraftAction action, ItemInstance item, SaveData data)
    {
        if (item == null) return "请先选择一件物品";
        if (data == null) return "无存档数据";
        switch (action)
        {
            case CraftAction.Salvage:
                return null;
            case CraftAction.Upgrade:
                if (item.RarityEnum == ItemRarity.Unique) return "独特装备无法升级";
                if (item.RarityEnum == ItemRarity.Rare) return "稀有装备已达最高稀有度";
                break;
            case CraftAction.Reroll:
                if (item.RarityEnum < ItemRarity.Magic) return "需要魔法或稀有装备";
                break;
            case CraftAction.ForgeUnique:
                if (item.RarityEnum == ItemRarity.Unique) return "已经是独特装备";
                if (ItemGenerator.UniquesForBase(item.BaseId).Count == 0) return "该底材没有对应的独特装备";
                break;
        }
        var (gold, embers) = Cost(action, item);
        if (data.Gold < gold) return $"金币不足（需要 {gold}）";
        if (data.Embers < embers) return $"灰烬不足（需要 {embers}）";
        return null;
    }

    public static bool Apply(CraftAction action, int invIndex, Rng rng, out string message)
    {
        message = "";
        var data = Game.I?.Data;
        if (data == null || invIndex < 0 || invIndex >= data.Inventory.Count) { message = "请先选择一件物品"; return false; }
        var item = data.Inventory[invIndex];
        string err = CannotApply(action, item, data);
        if (err != null) { message = err; return false; }

        switch (action)
        {
            case CraftAction.Salvage:
            {
                int embers = SalvageValue(item);
                data.Inventory.RemoveAt(invIndex);
                data.Embers += embers;
                message = $"分解 {item.DisplayName}，获得 {embers} 灰烬。";
                return true;
            }
            case CraftAction.Upgrade:
            {
                var (gold, embers) = Cost(action, item);
                ItemRarity target = item.RarityEnum == ItemRarity.Normal ? ItemRarity.Magic : ItemRarity.Rare;
                var upgraded = ItemGenerator.Create(item.BaseId, item.Ilvl, target, rng);
                data.Gold -= gold;
                data.Embers -= embers;
                data.Inventory[invIndex] = upgraded;
                message = $"稀有度提升：{upgraded.DisplayName}（{ItemGenerator.RarityName(target)}）";
                return true;
            }
            case CraftAction.Reroll:
            {
                var (gold, embers) = Cost(action, item);
                var rerolled = ItemGenerator.Create(item.BaseId, item.Ilvl, item.RarityEnum, rng);
                data.Gold -= gold;
                data.Embers -= embers;
                data.Inventory[invIndex] = rerolled;
                message = $"重铸词缀：{rerolled.DisplayName}";
                return true;
            }
            case CraftAction.ForgeUnique:
            {
                var (gold, embers) = Cost(action, item);
                var unique = ItemGenerator.CraftUniqueForBase(item.BaseId, item.Ilvl, rng);
                if (unique == null) { message = "该底材没有对应的独特装备"; return false; }
                data.Gold -= gold;
                data.Embers -= embers;
                data.Inventory[invIndex] = unique;
                message = $"熔铸成功：{unique.DisplayName}！";
                return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ cube recipes

    private static bool RarityMatches(ItemInstance item, string rarity)
        => string.Equals(item.Rarity ?? "normal", rarity ?? "normal", StringComparison.OrdinalIgnoreCase);

    /// <summary>Tries to find the inventory indices consumed by a cube recipe.</summary>
    public static bool TryFindCubeMatch(CubeRecipeDef def, out List<int> indices, out string baseId, out int maxIlvl)
    {
        indices = new List<int>();
        baseId = null;
        maxIlvl = 1;
        var data = Game.I?.Data;
        if (data == null || def == null) return false;
        int need = Math.Max(2, def.Count);
        if (def.Kind == "rarity_to_unique")
        {
            for (int i = 0; i < data.Inventory.Count && indices.Count < need; i++)
            {
                var it = data.Inventory[i];
                if (it == null || it.Slot != def.Slot || !RarityMatches(it, def.Rarity)) continue;
                indices.Add(i);
                maxIlvl = Math.Max(maxIlvl, it.Ilvl);
            }
            return indices.Count >= need && ItemGenerator.UniquesForSlot(def.Slot, maxIlvl).Count > 0;
        }
        if (def.Kind == "same_base_upgrade")
        {
            // group by base id
            var groups = new Dictionary<string, List<int>>();
            for (int i = 0; i < data.Inventory.Count; i++)
            {
                var it = data.Inventory[i];
                if (it == null || !RarityMatches(it, def.Rarity)) continue;
                if (!groups.TryGetValue(it.BaseId, out var list)) { list = new List<int>(); groups[it.BaseId] = list; }
                list.Add(i);
            }
            foreach (var kv in groups)
            {
                if (kv.Value.Count < need) continue;
                for (int k = 0; k < need; k++) indices.Add(kv.Value[k]);
                baseId = kv.Key;
                foreach (int idx in indices) maxIlvl = Math.Max(maxIlvl, data.Inventory[idx].Ilvl);
                return true;
            }
        }
        return false;
    }

    public static string RecipeStatus(CubeRecipeDef def)
    {
        if (TryFindCubeMatch(def, out var idx, out _, out _)) return "可合成";
        var data = Game.I?.Data;
        int have = 0;
        if (data != null && def != null)
        {
            if (def.Kind == "rarity_to_unique")
            {
                foreach (var it in data.Inventory)
                    if (it != null && it.Slot == def.Slot && RarityMatches(it, def.Rarity)) have++;
            }
            else if (def.Kind == "same_base_upgrade")
            {
                var counts = new Dictionary<string, int>();
                foreach (var it in data.Inventory)
                {
                    if (it == null || !RarityMatches(it, def.Rarity)) continue;
                    counts[it.BaseId] = counts.TryGetValue(it.BaseId, out int c) ? c + 1 : 1;
                    if (counts[it.BaseId] > have) have = counts[it.BaseId];
                }
            }
        }
        return $"{have}/{Math.Max(2, def?.Count ?? 3)}";
    }

    public static bool ApplyCube(CubeRecipeDef def, Rng rng, out string message)
    {
        message = "";
        var data = Game.I?.Data;
        if (data == null || def == null) return false;
        if (!TryFindCubeMatch(def, out var indices, out var baseId, out int maxIlvl))
        {
            message = "材料不足，无法执行方块配方";
            return false;
        }
        ItemInstance result = null;
        if (def.Kind == "rarity_to_unique")
        {
            result = ItemGenerator.RandomUniqueForSlot(def.Slot, maxIlvl, rng);
            if (result == null) { message = "没有可合成的独特装备"; return false; }
        }
        else if (def.Kind == "same_base_upgrade")
        {
            ItemRarity target = def.ResultRarity == "rare" ? ItemRarity.Rare : ItemRarity.Magic;
            result = ItemGenerator.Create(baseId, Math.Min(30, maxIlvl + 1), target, rng);
        }
        if (result == null) { message = "合成失败"; return false; }

        // remove highest indices first so indices stay valid
        indices.Sort();
        for (int i = indices.Count - 1; i >= 0; i--) data.Inventory.RemoveAt(indices[i]);
        if (data.Inventory.Count < SaveData.InventorySize) data.Inventory.Add(result);
        else { message = "背包已满，无法获得合成结果"; return false; }
        message = $"{def.Name}：获得 {result.DisplayName}";
        return true;
    }
}
