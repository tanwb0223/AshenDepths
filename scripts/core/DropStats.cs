using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Drop encyclopedia helpers + player drop statistics.
/// Reuses the real drop rules (ItemGenerator / Level.DropLoot / DataRegistry) instead of a second table.
/// Stats persisted in SaveData v6: DropCounts (key -> times obtained), DropFirstDepth (key -> first depth),
/// RarityCounts (rarity -> times obtained).
/// </summary>
public static class DropStats
{
    public static SaveData Data => Story.Data;

    // ------------------------------------------------------------------ statistics

    public static void OnItemObtained(ItemInstance item, string source = "")
    {
        var d = Data;
        if (d == null || item == null) return;
        d.DropCounts ??= new Dictionary<string, int>();
        d.DropFirstDepth ??= new Dictionary<string, int>();
        d.RarityCounts ??= new Dictionary<string, int>();
        int depth = Math.Max(1, d.Depth);
        string[] keys = { item.BaseId, item.Rarity ?? "normal" };
        foreach (var key in keys)
        {
            d.DropCounts[key] = (d.DropCounts.TryGetValue(key, out int c) ? c : 0) + 1;
            if (!d.DropFirstDepth.ContainsKey(key)) d.DropFirstDepth[key] = depth;
        }
        string rarity = item.Rarity ?? "normal";
        d.RarityCounts[rarity] = (d.RarityCounts.TryGetValue(rarity, out int rc) ? rc : 0) + 1;
        if (item.RarityEnum == ItemRarity.Unique && !string.IsNullOrEmpty(item.UniqueId))
        {
            string uk = "unique:" + item.UniqueId;
            d.DropCounts[uk] = (d.DropCounts.TryGetValue(uk, out int uc) ? uc : 0) + 1;
            if (!d.DropFirstDepth.ContainsKey(uk)) d.DropFirstDepth[uk] = depth;
        }
    }

    public static void OnGemObtained(string gemId)
    {
        var d = Data;
        if (d == null || string.IsNullOrEmpty(gemId)) return;
        d.DropCounts ??= new Dictionary<string, int>();
        d.DropFirstDepth ??= new Dictionary<string, int>();
        d.DropCounts[gemId] = (d.DropCounts.TryGetValue(gemId, out int c) ? c : 0) + 1;
        if (!d.DropFirstDepth.ContainsKey(gemId)) d.DropFirstDepth[gemId] = Math.Max(1, d.Depth);
    }

    public static int CountOf(string key)
        => Data?.DropCounts != null && Data.DropCounts.TryGetValue(key ?? "", out int v) ? v : 0;

    public static int FirstDepthOf(string key)
        => Data?.DropFirstDepth != null && Data.DropFirstDepth.TryGetValue(key ?? "", out int v) ? v : 0;

    public static int RarityCount(string rarity)
        => Data?.RarityCounts != null && Data.RarityCounts.TryGetValue(rarity ?? "normal", out int v) ? v : 0;

    public static int TotalItemsObtained()
    {
        int total = 0;
        if (Data?.RarityCounts != null)
            foreach (var kv in Data.RarityCounts) total += kv.Value;
        return total;
    }

    // ------------------------------------------------------------------ drop pool calculations (reuse real rules)

    /// <summary>Base drop roll chance for a non-boss monster (matches Level.DropLoot, including the floor modifier).</summary>
    public static float ItemDropChance(bool boss, bool elite, float magicFind, int depth, FloorModifierDef modifier = null)
    {
        var diff = Difficulty.Current;
        float depthBonus = 1f + Mathf.Max(0, depth - 1) * 0.02f;
        float chance = boss ? 1f : elite ? 0.42f : 0.16f * (1f + magicFind / 300f) * depthBonus;
        chance *= (diff?.DropChance ?? 1f) * (1f + (modifier?.DropBonusPct ?? 0f) / 100f);
        return Mathf.Clamp(chance, 0f, 1f);
    }

    public static float GemDropChance(bool boss, bool elite, int depth)
    {
        var gd = DataRegistry.GemDrop;
        if (boss) return 1f;
        float c = elite ? gd.Elite : gd.Normal + Mathf.Max(0, depth - 1) * gd.DepthPerLevel;
        return Mathf.Clamp(c, 0f, 0.8f);
    }

    /// <summary>Rarity weights used by ItemGenerator.RandomDrop (with difficulty bonuses + MF).</summary>
    public static (float normal, float magic, float rare, float unique) RarityWeights(float magicFind, bool bossBonus, bool elite = false)
    {
        var diff = Difficulty.Current;
        float mf = 1f + (magicFind + (diff?.MagicFindBonus ?? 0f)) / 100f;
        float wNormal = 100f;
        float wMagic = 44f * mf * (diff?.DropChance ?? 1f);
        float wRare = 12f * mf * (bossBonus ? 2.0f : 1f) * (diff?.RareBonus ?? 1f);
        float wUnique = 1.6f * mf * (bossBonus ? 2.5f : 1f) * (diff?.UniqueBonus ?? 1f);
        if (elite) wRare *= 1.25f;
        return (wNormal, wMagic, wRare, wUnique);
    }

    public static (float normal, float magic, float rare, float unique) RarityChances(float magicFind, bool bossBonus, bool elite = false)
    {
        var w = RarityWeights(magicFind, bossBonus, elite);
        float total = w.normal + w.magic + w.rare + w.unique;
        if (total <= 0f) return (0, 0, 0, 0);
        return (w.normal / total, w.magic / total, w.rare / total, w.unique / total);
    }

    /// <summary>Gems/runes that can drop, with approximate weight-based probabilities.</summary>
    public static List<(GemDef gem, float prob)> GemPool()
    {
        var list = new List<(GemDef, float)>();
        var gems = DataRegistry.GemList;
        if (gems == null || gems.Count == 0) return list;
        float total = 0f;
        foreach (var g in gems) total += g.Weight <= 0f ? 1f : g.Weight;
        foreach (var g in gems) list.Add((g, (g.Weight <= 0f ? 1f : g.Weight) / total));
        return list;
    }

    /// <summary>Eligible uniques for the given depth and class (same rules as RandomDrop).</summary>
    public static List<UniqueDef> UniquePool(int ilvl, string classId)
    {
        var list = new List<UniqueDef>();
        foreach (var u in DataRegistry.Uniques)
        {
            if (!DataRegistry.ClassAllows(u, classId)) continue;
            if (!DataRegistry.Bases.TryGetValue(u.Base, out var b)) continue;
            if (b.ReqLevel <= ilvl && u.ReqLevel <= ilvl + 1) list.Add(u);
        }
        return list;
    }

    /// <summary>Eligible equipment bases at the given item level (same rules as RandomBase).</summary>
    public static List<ItemBaseDef> BasePool(int ilvl)
    {
        var list = new List<ItemBaseDef>();
        foreach (var b in DataRegistry.BaseList)
            // charms (护符匣) only come from bosses / trials / the tower, never from random base rolls
            if (b.ReqLevel <= ilvl && b.Slot != "charm") list.Add(b);
        return list;
    }

    /// <summary>Sources listed in the drop encyclopedia.</summary>
    public static readonly (string id, string name)[] Sources =
    {
        ("monster", "普通怪物"), ("elite", "精英怪"), ("boss", "守层 Boss"),
        ("chest", "宝箱"), ("altar", "供奉祭坛"), ("shop", "皮普货摊"),
    };
}
