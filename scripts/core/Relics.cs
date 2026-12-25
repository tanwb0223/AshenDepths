using System;
using System.Collections.Generic;

namespace AshenDepths;

/// <summary>
/// Run-scoped relics (遗物): up to 6 relics held per run, offered as a choice of 2–3
/// from trial shrines, bosses (first clear of an endless boss) and Boss Rush waves.
/// Relic mods feed directly into SaveData.ComputeStats; death/return to menu clears them.
/// </summary>
public static class Relics
{
    public const int MaxHeld = 6;

    public static bool IsHeld(SaveData data, string id)
        => data?.Relics != null && data.Relics.Contains(id);

    public static int HeldCount(SaveData data) => data?.Relics?.Count ?? 0;

    public static bool CanOffer(SaveData data) => data != null && HeldCount(data) < MaxHeld;

    /// <summary>Returns up to <paramref name="count"/> unowned relic ids in deterministic random order.</summary>
    public static List<string> PickChoices(SaveData data, int count, int seed = 0)
    {
        var result = new List<string>();
        if (!CanOffer(data) || DataRegistry.Relics == null || DataRegistry.Relics.Count == 0) return result;
        var pool = new List<string>();
        foreach (var r in DataRegistry.Relics)
            if (r != null && !string.IsNullOrEmpty(r.Id) && !IsHeld(data, r.Id)) pool.Add(r.Id);
        if (pool.Count == 0) return result;
        var rng = seed != 0 ? new Rng(seed) : new Rng();
        rng.Shuffle(pool);
        for (int i = 0; i < pool.Count && i < count; i++) result.Add(pool[i]);
        return result;
    }

    /// <summary>Adds a relic to the run (idempotent) and marks it seen in the collection.</summary>
    public static bool Grant(SaveData data, string id)
    {
        if (data == null || string.IsNullOrEmpty(id) || !DataRegistry.RelicMap.ContainsKey(id)) return false;
        data.Relics ??= new List<string>();
        if (data.Relics.Contains(id) || data.Relics.Count >= MaxHeld) return false;
        data.Relics.Add(id);
        data.SeenRelics ??= new List<string>();
        if (!data.SeenRelics.Contains(id))
        {
            data.SeenRelics.Add(id);
            Achievements.RefreshCodex();
        }
        Achievements.OnEvent("relic_get");
        if (data.Relics.Count >= MaxHeld) Achievements.OnFlag("relic_full");
        return true;
    }

    /// <summary>Clears all held relics (run ended / death / return to menu).</summary>
    public static void ClearHeld(SaveData data)
    {
        if (data?.Relics != null) data.Relics.Clear();
    }
}
