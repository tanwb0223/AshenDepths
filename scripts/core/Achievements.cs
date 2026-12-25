using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Data-driven achievements (data/achievements.json). Conditions are fed through unified
/// event hooks: counter events (kill / elite_kill / boss_kill / craft / socket / quest_done /
/// main_quest_done / npc_talk / shop_buy / gem_get / codex_* / difficulty_clear ...),
/// max events (depth / level / chapter) and flag events (equip_*, ending).
/// Rewards (gold / embers) are granted exactly once when an achievement unlocks.
/// </summary>
public static class Achievements
{
    public static SaveData Data => Story.Data; // honours Story.Override for tests

    public static bool IsUnlocked(string id)
        => Data?.Achievements != null && Data.Achievements.Contains(id);

    public static int Progress(string id)
    {
        var def = DataRegistry.Achievement(id);
        if (def == null || Data == null) return 0;
        if (IsUnlocked(id)) return Math.Max(1, def.Target);
        return Data.AchievementProgress != null && Data.AchievementProgress.TryGetValue(id, out int v) ? v : 0;
    }

    public static int UnlockedCount()
    {
        if (Data?.Achievements == null) return 0;
        int n = 0;
        foreach (var id in Data.Achievements) if (DataRegistry.AchievementMap.ContainsKey(id)) n++;
        return n;
    }

    public static string CategoryName(string cat) => cat switch
    {
        "combat" => "战斗与击杀",
        "depth" => "层数与 Boss",
        "gear" => "装备与套装",
        "skill" => "技能与等级",
        "craft" => "锻造与镶嵌",
        "story" => "剧情与任务",
        "npc" => "NPC 与商店",
        "explore" => "探索与难度",
        "collect" => "收集进度",
        _ => cat,
    };

    public static readonly string[] CategoryOrder = { "combat", "depth", "gear", "skill", "craft", "story", "npc", "explore", "collect" };

    // ------------------------------------------------------------------ event hooks

    /// <summary>Counter event (+1 by default). param optionally filters (boss id / craft action / difficulty).</summary>
    public static void OnEvent(string ev, string param = null, int delta = 1)
    {
        var data = Data;
        if (data == null || delta <= 0) return;
        foreach (var def in DataRegistry.Achievements)
        {
            if (def == null || def.Event != ev) continue;
            if (def.Kind != "counter") continue;
            if (!string.IsNullOrEmpty(def.Param) && def.Param != (param ?? "")) continue;
            if (IsUnlocked(def.Id)) continue;
            int cur = Progress(def.Id) + delta;
            int target = Math.Max(1, def.Target);
            data.AchievementProgress ??= new Dictionary<string, int>();
            data.AchievementProgress[def.Id] = Math.Min(target, cur);
            if (cur >= target) Unlock(def.Id);
        }
        // distinct-set progress event (e.g. runeword_all counts unique crafted runewords)
        if (ev == "runeword_all" && data.SeenRunewords != null)
        {
            foreach (var def in DataRegistry.Achievements)
            {
                if (def == null || def.Event != "runeword_all" || def.Kind != "counter") continue;
                if (IsUnlocked(def.Id)) continue;
                int target = Math.Max(1, def.Target);
                int cur = Math.Min(target, data.SeenRunewords.Count);
                data.AchievementProgress ??= new Dictionary<string, int>();
                data.AchievementProgress[def.Id] = cur;
                if (cur >= target) Unlock(def.Id);
            }
        }
    }

    /// <summary>Max event: records the highest observed value (depth / level / chapter).</summary>
    public static void OnValue(string ev, int value)
    {
        var data = Data;
        if (data == null) return;
        foreach (var def in DataRegistry.Achievements)
        {
            if (def == null || def.Event != ev || def.Kind != "max") continue;
            if (IsUnlocked(def.Id)) continue;
            int cur = Math.Max(Progress(def.Id), value);
            int target = Math.Max(1, def.Target);
            data.AchievementProgress ??= new Dictionary<string, int>();
            data.AchievementProgress[def.Id] = Math.Min(target, cur);
            if (cur >= target) Unlock(def.Id);
        }
    }

    /// <summary>Flag event: unlocks once when the condition is true.</summary>
    public static void OnFlag(string ev, string param = null)
    {
        var data = Data;
        if (data == null) return;
        foreach (var def in DataRegistry.Achievements)
        {
            if (def == null || def.Event != ev || def.Kind != "flag") continue;
            if (IsUnlocked(def.Id)) continue;
            if (!string.IsNullOrEmpty(def.Param) && def.Param != (param ?? "")) continue;
            data.AchievementProgress ??= new Dictionary<string, int>();
            data.AchievementProgress[def.Id] = Math.Max(1, def.Target);
            Unlock(def.Id);
        }
    }

    /// <summary>Unlocks an achievement (idempotent) and grants its reward exactly once.</summary>
    public static bool Unlock(string id)
    {
        var data = Data;
        var def = DataRegistry.Achievement(id);
        if (data == null || def == null) return false;
        data.Achievements ??= new List<string>();
        if (data.Achievements.Contains(id)) return false;
        data.Achievements.Add(id);
        data.AchievementProgress ??= new Dictionary<string, int>();
        data.AchievementProgress[id] = Math.Max(1, def.Target);
        // reward (gold / embers) granted once, directly to the save (no recursion through events)
        if (def.Reward != null)
        {
            if (def.Reward.Gold > 0) data.Gold += def.Reward.Gold;
            if (def.Reward.Embers > 0) data.Embers += def.Reward.Embers;
        }
        Game.I?.Ui?.Hud?.ShowAchievementToast(def);
        AudioManager.I?.PlaySfx("levelup", -10f, 0.04f);
        return true;
    }

    // ------------------------------------------------------------------ derived checks

    /// <summary>Re-evaluates equipment-derived flags (rare/unique/set counts) and depth/level/chapter values.</summary>
    public static void RefreshDerived()
    {
        var data = Data;
        if (data == null) return;
        int rareOrUnique = 0, unique = 0;
        var setCounts = new Dictionary<string, int>();
        foreach (var it in data.EquippedItems())
        {
            if (it == null) continue;
            if (it.RarityEnum >= ItemRarity.Rare) rareOrUnique++;
            if (it.RarityEnum == ItemRarity.Unique) unique++;
            if (!string.IsNullOrEmpty(it.SetId))
                setCounts[it.SetId] = setCounts.TryGetValue(it.SetId, out int c) ? c + 1 : 1;
        }
        if (rareOrUnique >= 1) OnFlag("equip_rare");
        if (unique >= 1) OnFlag("equip_unique");
        foreach (var kv in setCounts)
        {
            if (kv.Value >= 2) OnFlag("set_equip_2");
            if (kv.Value >= 3) OnFlag("set_equip_3");
            if (kv.Key == "abysswalker" && kv.Value >= 3) OnFlag("set_equip_abysswalker");
        }
        OnValue("level", data.Level);
        OnValue("depth", data.Depth);
        OnValue("chapter", data.Chapter);
    }

    /// <summary>Re-evaluates codex-based counters from the current codex state.</summary>
    public static void RefreshCodex()
    {
        var data = Data;
        if (data == null) return;
        SyncCounter("codex_monster", data.SeenMonsters?.Count ?? 0);
        SyncCounter("codex_base", data.SeenBases?.Count ?? 0);
        SyncCounter("codex_unique", data.SeenUniques?.Count ?? 0);
        int sets = 0;
        var seenSets = new HashSet<string>();
        if (data.SeenUniques != null)
            foreach (var uid in data.SeenUniques)
                if (DataRegistry.UniqueMap.TryGetValue(uid, out var u) && !string.IsNullOrEmpty(u.SetId)) seenSets.Add(u.SetId);
        sets = seenSets.Count;
        SyncCounter("codex_set", sets);
    }

    private static void SyncCounter(string ev, int value)
    {
        var data = Data;
        if (data == null) return;
        foreach (var def in DataRegistry.Achievements)
        {
            if (def == null || def.Event != ev || def.Kind != "counter") continue;
            if (IsUnlocked(def.Id)) continue;
            int target = Math.Max(1, def.Target);
            data.AchievementProgress ??= new Dictionary<string, int>();
            int cur = Math.Min(target, Math.Max(Progress(def.Id), value));
            data.AchievementProgress[def.Id] = cur;
            if (cur >= target) Unlock(def.Id);
        }
    }
}
