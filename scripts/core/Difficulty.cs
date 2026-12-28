using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Difficulty helpers (D2-style Normal / Nightmare / Hell) driven by data/difficulty.json.</summary>
public static class Difficulty
{
    public static SaveData Data => Story.Data; // honours Story.Override for tests

    public static DifficultyDef Current => DataRegistry.DifficultyFor(Data?.Difficulty);

    public static DifficultyDef Get(string id) => DataRegistry.DifficultyFor(id);

    public static bool IsUnlocked(string id, SaveData data = null)
    {
        data ??= Data;
        if (data == null) return false;
        if (id == "normal" || string.IsNullOrEmpty(id)) return true;
        return data.UnlockedDifficulties != null && data.UnlockedDifficulties.Contains(id);
    }

    /// <summary>Unlocks the difficulty whose unlock condition is the given cleared difficulty id.</summary>
    public static DifficultyDef UnlockAfter(string clearedId, SaveData data = null)
    {
        data ??= Data;
        if (data == null) return null;
        data.UnlockedDifficulties ??= new List<string> { "normal" };
        foreach (var d in DataRegistry.Difficulties)
        {
            if (d == null || d.Unlock != clearedId) continue;
            if (!data.UnlockedDifficulties.Contains(d.Id))
            {
                data.UnlockedDifficulties.Add(d.Id);
                return d;
            }
        }
        return null;
    }

    /// <summary>Called when the final boss / ending is cleared on the current difficulty: unlocks the next one.</summary>
    public static void MarkCleared(SaveData data = null)
    {
        data ??= Data;
        if (data == null) return;
        string cur = string.IsNullOrEmpty(data.Difficulty) ? "normal" : data.Difficulty;
        var unlocked = UnlockAfter(cur, data);
        if (unlocked != null)
            Game.I?.Notify($"解锁新难度：{unlocked.Name}！", Color.FromHtml(string.IsNullOrEmpty(unlocked.Color) ? "#ffd84a" : unlocked.Color));
    }

    /// <summary>Switches the active difficulty (must be unlocked) and rebuilds the current floor.</summary>
    public static bool SwitchTo(string id, bool rebuildFloor = true)
    {
        var data = Data;
        if (data == null || !DataRegistry.DifficultyMap.ContainsKey(id)) return false;
        if (!IsUnlocked(id, data)) return false;
        if (data.Difficulty == id) return false;
        // Boss Rush uses an isolated snapshot and its own arena levels; rebuilding the floor
        // here would replace the rush arena with a normal level mid-run.
        if (Game.I != null && Game.I.InBossRush) return false;
        data.Difficulty = id;
        var def = DataRegistry.DifficultyFor(id);
        Game.I?.Notify($"难度已切换：{def.Name}", Color.FromHtml(string.IsNullOrEmpty(def.Color) ? "#ffd84a" : def.Color));
        if (Game.I != null && Game.I.InGame && rebuildFloor)
        {
            var lv = Game.I.Level;
            if (lv != null && GodotObject.IsInstanceValid(lv) && !lv.BossRushMode)
            {
                // Open world: switching difficulty starts a fresh world state on the new difficulty
                // (bosses/gates/chests/shrines/campfires/dead spawns reset) so story bosses including
                // depth 15 can be fought again for the difficulty unlock chain. EnterFloor then
                // moves the hero to the current region entrance and respawns the nearby regions.
                lv.ResetWorldForNewDifficulty(data.Depth);
                Game.I.EnterFloor(data.Depth);
            }
            else
            {
                data.RegionStates = new Dictionary<int, WorldRegionSave>();
                Game.I.EnterFloor(data.Depth);
            }
            Game.I.Save();
        }
        return true;
    }

    public static float ResValue(DifficultyDef d, float baseRes)
    {
        if (d == null || baseRes >= 100f) return baseRes;
        return Mathf.Min(95f, baseRes + d.MonsterResist);
    }
}
