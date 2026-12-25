using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>
/// Codex (图鉴): runtime unlock records for monsters / equipment bases / uniques / skills / gems.
/// Monster = encountered, equipment = obtained or identified, skill = learned, gem = obtained.
/// State is stored in SaveData v6 and persisted with the save.
/// </summary>
public static class Codex
{
    public static SaveData Data => Story.Data; // honours Story.Override for tests

    private static bool Mark(List<string> list, string id)
    {
        if (list == null || string.IsNullOrEmpty(id)) return false;
        if (list.Contains(id)) return false;
        list.Add(id);
        return true;
    }

    public static bool IsMonsterSeen(string id) => Data?.SeenMonsters != null && Data.SeenMonsters.Contains(id);
    public static bool IsBaseSeen(string id) => Data?.SeenBases != null && Data.SeenBases.Contains(id);
    public static bool IsUniqueSeen(string id) => Data?.SeenUniques != null && Data.SeenUniques.Contains(id);
    public static bool IsSkillSeen(string id) => Data?.SeenSkills != null && Data.SeenSkills.Contains(id);
    public static bool IsGemSeen(string id) => Data?.SeenGems != null && Data.SeenGems.Contains(id);
    public static bool IsRunewordSeen(string id) => Data?.SeenRunewords != null && Data.SeenRunewords.Contains(id);
    public static bool IsRelicSeen(string id) => Data?.SeenRelics != null && Data.SeenRelics.Contains(id);

    /// <summary>Relic obtained (in any run) -> recorded in the relic codex tab.</summary>
    public static void OnRelicObtained(string relicId)
    {
        var d = Data;
        if (d == null || string.IsNullOrEmpty(relicId)) return;
        d.SeenRelics ??= new List<string>();
        if (Mark(d.SeenRelics, relicId))
            Achievements.RefreshCodex();
    }

    /// <summary>Monster encountered (spawned / aggroed / killed).</summary>
    public static void OnMonsterEncountered(string monsterId)
    {
        var d = Data;
        if (d == null || string.IsNullOrEmpty(monsterId)) return;
        d.SeenMonsters ??= new List<string>();
        if (Mark(d.SeenMonsters, monsterId))
            Achievements.RefreshCodex();
    }

    /// <summary>Equipment base / unique obtained or identified (picked up, crafted, rewarded, equipped).</summary>
    public static void OnItemObtained(ItemInstance item)
    {
        var d = Data;
        if (d == null || item == null) return;
        d.SeenBases ??= new List<string>();
        d.SeenUniques ??= new List<string>();
        bool changed = Mark(d.SeenBases, item.BaseId);
        if (item.RarityEnum == ItemRarity.Unique && !string.IsNullOrEmpty(item.UniqueId))
            changed |= Mark(d.SeenUniques, item.UniqueId);
        if (changed) Achievements.RefreshCodex();
    }

    public static void OnSkillLearned(string skillId)
    {
        var d = Data;
        if (d == null || string.IsNullOrEmpty(skillId)) return;
        d.SeenSkills ??= new List<string>();
        Mark(d.SeenSkills, skillId);
    }

    public static void OnGemObtained(string gemId)
    {
        var d = Data;
        if (d == null || string.IsNullOrEmpty(gemId)) return;
        d.SeenGems ??= new List<string>();
        if (Mark(d.SeenGems, gemId))
        {
            Achievements.OnEvent("gem_get");
            Achievements.RefreshCodex();
        }
    }

    public static void OnRunewordSeen(string runewordId)
    {
        var d = Data;
        if (d == null || string.IsNullOrEmpty(runewordId)) return;
        d.SeenRunewords ??= new List<string>();
        Mark(d.SeenRunewords, runewordId);
    }

    // ------------------------------------------------------------------ counts for panel headers

    public static (int seen, int total) MonsterProgress() => ((Data?.SeenMonsters?.Count ?? 0), DataRegistry.Monsters.Count);
    public static (int seen, int total) BaseProgress() => ((Data?.SeenBases?.Count ?? 0), DataRegistry.BaseList.Count);
    public static (int seen, int total) UniqueProgress() => ((Data?.SeenUniques?.Count ?? 0), DataRegistry.Uniques.Count);
    public static (int seen, int total) SkillProgress() => ((Data?.SeenSkills?.Count ?? 0), DataRegistry.Skills.Count);
    public static (int seen, int total) GemProgress() => ((Data?.SeenGems?.Count ?? 0), DataRegistry.GemList.Count);
    public static (int seen, int total) RunewordProgress() => ((Data?.SeenRunewords?.Count ?? 0), DataRegistry.Runewords.Count);
    public static (int seen, int total) RelicProgress() => ((Data?.SeenRelics?.Count ?? 0), DataRegistry.Relics.Count);

    /// <summary>Unlock hint for a locked entry (no spoilers).</summary>
    public static string MonsterHint() => "在冒险中遭遇该怪物后解锁";
    public static string BaseHint() => "获得或鉴定该装备底材后解锁";
    public static string UniqueHint() => "获得该独特装备后解锁";
    public static string SkillHint() => "学习该技能后解锁";
    public static string GemHint() => "获得该宝石或符文后解锁";
    public static string RelicHint() => "在试炼神龛 / 首领 / 试炼塔中选择该遗物后解锁";
}
