using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>合成动作类型（参考暗黑2 赫拉迪姆方块与手工合成）。</summary>
public enum CraftAction { Salvage = 0, Upgrade = 1, Reroll = 2, ForgeUnique = 3, Enhance = 4 }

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
        CraftAction.Enhance => "强化装备",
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
        if (action == CraftAction.Enhance) return ItemGenerator.EnhanceCost(item);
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
                if (item.RarityEnum == ItemRarity.Unique) return "独特装备无法重铸";
                if (item.RarityEnum < ItemRarity.Magic) return "需要魔法或稀有装备";
                break;
            case CraftAction.ForgeUnique:
                if (item.RarityEnum == ItemRarity.Unique) return "已经是独特装备";
                if (ItemGenerator.UniquesForBase(item.BaseId, -1, data.ClassId).Count == 0) return "该底材没有对应的独特装备";
                break;
            case CraftAction.Enhance:
                return ItemGenerator.CannotEnhance(item, data);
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
                Story.OnCraft("salvage");
                return true;
            }
            case CraftAction.Upgrade:
            {
                var (gold, embers) = Cost(action, item);
                ItemRarity target = item.RarityEnum == ItemRarity.Normal ? ItemRarity.Magic : ItemRarity.Rare;
                var upgraded = ItemGenerator.Create(item.BaseId, item.Ilvl, target, rng);
                upgraded.Upgrade = item.Upgrade;
                var overUp = PreserveSockets(item, upgraded);
                data.Gold -= gold;
                data.Embers -= embers;
                data.Inventory[invIndex] = upgraded;
                Codex.OnItemObtained(upgraded);
                message = $"稀有度提升：{upgraded.DisplayName}（{ItemGenerator.RarityName(target)}）";
                message += ReturnOverflowGems(data, overUp);
                Story.OnCraft("upgrade");
                return true;
            }
            case CraftAction.Reroll:
            {
                var (gold, embers) = Cost(action, item);
                var rerolled = ItemGenerator.Create(item.BaseId, item.Ilvl, item.RarityEnum, rng);
                rerolled.Upgrade = item.Upgrade;
                var overReroll = PreserveSockets(item, rerolled);
                data.Gold -= gold;
                data.Embers -= embers;
                data.Inventory[invIndex] = rerolled;
                Codex.OnItemObtained(rerolled);
                message = $"重铸词缀：{rerolled.DisplayName}";
                message += ReturnOverflowGems(data, overReroll);
                Story.OnCraft("reroll");
                return true;
            }
            case CraftAction.ForgeUnique:
            {
                var (gold, embers) = Cost(action, item);
                var unique = ItemGenerator.CraftUniqueForBase(item.BaseId, item.Ilvl, rng, data.ClassId);
                if (unique == null) { message = "该底材没有对应的独特装备"; return false; }
                data.Gold -= gold;
                data.Embers -= embers;
                unique.Upgrade = item.Upgrade;
                var overForge = PreserveSockets(item, unique);
                data.Inventory[invIndex] = unique;
                Codex.OnItemObtained(unique);
                message = $"熔铸成功：{unique.DisplayName}！";
                message += ReturnOverflowGems(data, overForge);
                Story.OnCraft("forge");
                return true;
            }
            case CraftAction.Enhance:
            {
                var (gold, embers) = Cost(action, item);
                data.Gold -= gold;
                data.Embers -= embers;
                item.Upgrade = Math.Min(ItemInstance.MaxUpgrade, item.Upgrade + 1);
                message = $"强化成功：{item.BaseDisplayName} +{item.Upgrade}（-{gold}金 -{embers}烬）";
                Achievements.OnEvent("enhance");
                Story.OnCraft("enhance");
                return true;
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ sockets / gems

    /// <summary>
    /// Carries sockets &amp; socketed gems/runes over to a re-created item (clamped to the new rarity's
    /// socket cap) and re-evaluates the runeword. Gems that no longer fit are returned for the stash.
    /// </summary>
    private static List<string> PreserveSockets(ItemInstance from, ItemInstance to)
    {
        var overflow = new List<string>();
        if (from == null || to == null) return overflow;
        int max = SocketMaxFor(to.RarityEnum);
        var kept = new List<string>();
        if (from.Socketed != null)
            foreach (var gid in from.Socketed)
            {
                if (string.IsNullOrEmpty(gid) || !DataRegistry.GemMap.ContainsKey(gid)) continue;
                if (kept.Count < max) kept.Add(gid);
                else overflow.Add(gid);
            }
        to.Socketed = kept;
        to.SocketCount = Math.Clamp(Math.Max(from.SocketCount, kept.Count), 0, max);
        var rw = DataRegistry.MatchRuneword(to);
        to.RunewordId = rw != null ? rw.Id : null;
        return overflow;
    }

    private static string ReturnOverflowGems(SaveData data, List<string> overflow)
    {
        if (data == null || overflow == null || overflow.Count == 0) return "";
        data.Gems ??= new Dictionary<string, int>();
        foreach (var gid in overflow)
            data.Gems[gid] = (data.Gems.TryGetValue(gid, out int c) ? c : 0) + 1;
        return $"（{overflow.Count} 颗宝石已退回库存）";
    }

    public static int SocketMaxFor(ItemRarity rarity)
    {
        var sc = Defs?.Socket;
        if (sc == null) return 0;
        return rarity switch
        {
            ItemRarity.Normal => sc.MaxNormal,
            ItemRarity.Magic => sc.MaxMagic,
            ItemRarity.Rare => sc.MaxRare,
            ItemRarity.Unique => sc.MaxUnique,
            _ => 0,
        };
    }

    public static (int gold, int embers) SocketAddCost(ItemInstance item)
    {
        var sc = Defs?.Socket;
        if (sc == null) return (0, 0);
        int extra = Math.Max(0, (item?.Ilvl ?? 1) - 1);
        return (sc.Gold + extra * sc.GoldPerIlvl, sc.Embers + extra * sc.EmbersPerIlvl);
    }

    public static string CannotAddSocket(ItemInstance item, SaveData data)
    {
        if (item == null) return "请先选择一件物品";
        if (data == null) return "无存档数据";
        int max = SocketMaxFor(item.RarityEnum);
        if (item.SocketCount >= max) return $"已达最大孔数（{max}）";
        var (gold, embers) = SocketAddCost(item);
        if (data.Gold < gold) return $"金币不足（需要 {gold}）";
        if (data.Embers < embers) return $"灰烬不足（需要 {embers}）";
        return null;
    }

    public static bool AddSocket(int invIndex, out string message)
    {
        message = "";
        var data = Game.I?.Data;
        if (data == null || invIndex < 0 || invIndex >= data.Inventory.Count) { message = "请先选择一件物品"; return false; }
        var item = data.Inventory[invIndex];
        string err = CannotAddSocket(item, data);
        if (err != null) { message = err; return false; }
        var (gold, embers) = SocketAddCost(item);
        data.Gold -= gold;
        data.Embers -= embers;
        item.SocketCount++;
        message = $"打孔成功：{item.DisplayName}（{item.SocketCount}/{SocketMaxFor(item.RarityEnum)} 孔）";
        return true;
    }

    public static string CannotSocketGem(ItemInstance item, string gemId, SaveData data)
    {
        if (item == null) return "请先选择一件物品";
        if (data == null) return "无存档数据";
        var gem = DataRegistry.Gem(gemId);
        if (gem == null) return "未知的宝石/符文";
        if (item.SocketCount <= 0) return "该装备没有镶嵌孔（先打孔）";
        if ((item.Socketed?.Count ?? 0) >= item.SocketCount) return "镶嵌孔已满";
        if (!data.Gems.TryGetValue(gemId, out int count) || count <= 0) return $"没有 {gem.Name}";
        return null;
    }

    /// <summary>Rune upgrade chain: 3 identical runes -> 1 next-tier rune.</summary>
    public static readonly Dictionary<string, string> RuneUpgrades = new()
    {
        ["rune_el"] = "rune_tir",
        ["rune_tir"] = "rune_sol",
        ["rune_sol"] = "rune_nef",
        ["rune_nef"] = "rune_ort",
        ["rune_ort"] = "rune_ral",
    };

    public static bool CanUpgradeRune(string runeId, out string nextId)
    {
        nextId = null;
        var data = Game.I?.Data;
        if (data?.Gems == null || string.IsNullOrEmpty(runeId)) return false;
        if (!RuneUpgrades.TryGetValue(runeId, out nextId)) return false;
        if (!DataRegistry.GemMap.ContainsKey(nextId)) return false;
        return data.Gems.TryGetValue(runeId, out int c) && c >= 3;
    }

    /// <summary>Consumes 3 same-tier runes and yields 1 next-tier rune (el→tir→sol→nef→ort→ral).</summary>
    public static bool UpgradeRune(string runeId, out string message)
    {
        message = "";
        var data = Game.I?.Data;
        if (data == null) return false;
        if (!RuneUpgrades.TryGetValue(runeId, out string nextId))
        {
            message = "该符文已是最高阶或无法升阶";
            return false;
        }
        data.Gems ??= new Dictionary<string, int>();
        int have = data.Gems.TryGetValue(runeId, out int c) ? c : 0;
        if (have < 3)
        {
            message = "需要 3 个同种符文才能升阶";
            return false;
        }
        if (have == 3) data.Gems.Remove(runeId);
        else data.Gems[runeId] = have - 3;
        data.Gems[nextId] = (data.Gems.TryGetValue(nextId, out int nc) ? nc : 0) + 1;
        Codex.OnGemObtained(nextId);
        string nm = DataRegistry.Gem(runeId)?.Name ?? runeId;
        string nn = DataRegistry.Gem(nextId)?.Name ?? nextId;
        message = $"符文升阶：3 × {nm} → 1 × {nn}";
        Achievements.OnEvent("rune_upgrade");
        return true;
    }

    public static bool SocketGem(int invIndex, string gemId, out string message)
    {
        message = "";
        var data = Game.I?.Data;
        if (data == null || invIndex < 0 || invIndex >= data.Inventory.Count) { message = "请先选择一件物品"; return false; }
        var item = data.Inventory[invIndex];
        string err = CannotSocketGem(item, gemId, data);
        if (err != null) { message = err; return false; }
        var gem = DataRegistry.Gem(gemId);
        item.Socketed.Add(gemId);
        data.Gems[gemId] = data.Gems[gemId] - 1;
        if (data.Gems[gemId] <= 0) data.Gems.Remove(gemId);
        message = $"将 {gem.Name} 镶嵌到 {item.DisplayName}（{item.Socketed.Count}/{item.SocketCount}）。";
        Story.OnSocket(gemId);
        UpdateRuneword(item, data, ref message);
        return true;
    }

    /// <summary>Re-evaluates the item's runeword after its socketed runes change; fires achievements/notifications.</summary>
    private static void UpdateRuneword(ItemInstance item, SaveData data, ref string message)
    {
        if (item == null) return;
        string oldRw = item.RunewordId;
        var rw = DataRegistry.MatchRuneword(item);
        string newId = rw != null ? rw.Id : null;
        if (newId == oldRw) return;
        item.RunewordId = newId;
        if (rw != null)
        {
            message += $" 触发符文之语「{rw.Name}」！";
            // record the runeword in the collection BEFORE firing the achievement event:
            // runeword_all counts SeenRunewords, so the last distinct runeword used to see a stale count
            // and the "all runewords" achievement could never unlock.
            if (data != null)
            {
                data.SeenRunewords ??= new List<string>();
                if (!data.SeenRunewords.Contains(rw.Id)) data.SeenRunewords.Add(rw.Id);
            }
            Story.OnRunewordCrafted(rw.Id);
        }
        else if (!string.IsNullOrEmpty(oldRw))
        {
            message += " 符文之语效果消失。";
        }
    }

    public static bool ClearSockets(int invIndex, out string message)
    {
        message = "";
        var data = Game.I?.Data;
        if (data == null || invIndex < 0 || invIndex >= data.Inventory.Count) { message = "请先选择一件物品"; return false; }
        var item = data.Inventory[invIndex];
        if (item.Socketed == null || item.Socketed.Count == 0) { message = "没有可取出的宝石"; return false; }
        int cost = 15 * item.Socketed.Count;
        var sc = Defs?.Socket;
        if (sc != null) cost = sc.UnsocketGoldPerGem * item.Socketed.Count;
        if (data.Gold < cost) { message = $"金币不足（需要 {cost}）"; return false; }
        data.Gold -= cost;
        foreach (var gid in item.Socketed)
        {
            if (!DataRegistry.GemMap.ContainsKey(gid)) continue;
            data.Gems[gid] = (data.Gems.TryGetValue(gid, out int c) ? c : 0) + 1;
        }
        item.Socketed.Clear();
        item.RunewordId = null;
        message = $"取出了全部宝石（花费 {cost} 金币）。";
        return true;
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
            return indices.Count >= need && ItemGenerator.UniquesForSlot(def.Slot, maxIlvl, data.ClassId).Count > 0;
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
        if (def.Kind == "same_base_unique")
        {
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
                int mx = 1;
                foreach (int idx in kv.Value) mx = Math.Max(mx, data.Inventory[idx].Ilvl);
                if (ItemGenerator.UniquesForBase(kv.Key, mx, data.ClassId).Count == 0) continue;
                for (int k = 0; k < need; k++) indices.Add(kv.Value[k]);
                baseId = kv.Key;
                maxIlvl = mx;
                return true;
            }
            return false;
        }
        if (def.Kind == "same_slot_reroll" || def.Kind == "unique_slot_reroll")
        {
            var groups = new Dictionary<string, List<int>>();
            for (int i = 0; i < data.Inventory.Count; i++)
            {
                var it = data.Inventory[i];
                if (it == null || !RarityMatches(it, def.Rarity)) continue;
                if (!groups.TryGetValue(it.Slot, out var list)) { list = new List<int>(); groups[it.Slot] = list; }
                list.Add(i);
            }
            foreach (var kv in groups)
            {
                if (kv.Value.Count < need) continue;
                if (def.Kind == "unique_slot_reroll" && ItemGenerator.UniquesForSlot(kv.Key, -1, data.ClassId).Count == 0) continue;
                for (int k = 0; k < need; k++) indices.Add(kv.Value[k]);
                baseId = data.Inventory[kv.Value[0]].BaseId;
                foreach (int idx in indices) maxIlvl = Math.Max(maxIlvl, data.Inventory[idx].Ilvl);
                return true;
            }
            return false;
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
            else if (def.Kind == "same_base_upgrade" || def.Kind == "same_base_unique")
            {
                var counts = new Dictionary<string, int>();
                foreach (var it in data.Inventory)
                {
                    if (it == null || !RarityMatches(it, def.Rarity)) continue;
                    counts[it.BaseId] = counts.TryGetValue(it.BaseId, out int c) ? c + 1 : 1;
                    if (counts[it.BaseId] > have) have = counts[it.BaseId];
                }
            }
            else if (def.Kind == "same_slot_reroll" || def.Kind == "unique_slot_reroll")
            {
                var counts = new Dictionary<string, int>();
                foreach (var it in data.Inventory)
                {
                    if (it == null || !RarityMatches(it, def.Rarity)) continue;
                    counts[it.Slot] = counts.TryGetValue(it.Slot, out int c) ? c + 1 : 1;
                    if (counts[it.Slot] > have) have = counts[it.Slot];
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
            result = ItemGenerator.RandomUniqueForSlot(def.Slot, maxIlvl, rng, data.ClassId);
            if (result == null) { message = "没有可合成的独特装备"; return false; }
        }
        else if (def.Kind == "same_base_upgrade")
        {
            ItemRarity target = def.ResultRarity == "rare" ? ItemRarity.Rare : ItemRarity.Magic;
            result = ItemGenerator.Create(baseId, Math.Min(30, maxIlvl + 1), target, rng);
        }
        else if (def.Kind == "same_base_unique")
        {
            result = ItemGenerator.CraftUniqueForBase(baseId, Math.Min(30, maxIlvl + 2), rng, data.ClassId);
            if (result == null) { message = "该底材没有对应独特装备"; return false; }
        }
        else if (def.Kind == "same_slot_reroll")
        {
            result = ItemGenerator.Create(baseId, Math.Min(30, maxIlvl + 2), ItemRarity.Rare, rng);
        }
        else if (def.Kind == "unique_slot_reroll")
        {
            string slot = indices.Count > 0 ? data.Inventory[indices[0]].Slot : "weapon";
            result = ItemGenerator.RandomUniqueForSlot(slot, Math.Min(30, maxIlvl + 1), rng, data.ClassId);
            if (result == null) { message = "没有可替换的独特装备"; return false; }
        }
        if (result == null) { message = "合成失败"; return false; }

        // remove highest indices first so indices stay valid
        indices.Sort();
        for (int i = indices.Count - 1; i >= 0; i--) data.Inventory.RemoveAt(indices[i]);
        if (data.Inventory.Count < SaveData.InventorySize) data.Inventory.Add(result);
        else { message = "背包已满，无法获得合成结果"; return false; }
        Codex.OnItemObtained(result);
        message = $"{def.Name}：获得 {result.DisplayName}";
        Achievements.OnEvent("cube_recipe");
        Story.OnCraft("cube");
        return true;
    }
}
