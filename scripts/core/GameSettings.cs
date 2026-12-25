using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Persisted user settings (audio volumes, fullscreen, skill hotkeys) stored in user://settings.cfg.</summary>
public static class GameSettings
{
    public const string Path = "user://settings.cfg";

    public static float MusicVolume = 0.7f;
    public static float SfxVolume = 1.0f;
    public static bool Fullscreen = false;
    public static bool AutoPotion = false;
    public static int LastSlot = 0;

    /// <summary>Custom skill hotkeys: skill id -> key label ("1".."9","0","F1".."F8").</summary>
    public static readonly Dictionary<string, string> SkillKeys = new();

    /// <summary>Keys that can be assigned to an active/summon skill (no overlap with movement / UI keys).</summary>
    public static readonly string[] BindableKeys =
    {
        "1", "2", "3", "4", "5", "6", "7", "8", "9", "0",
        "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8",
    };

    private static bool IsSmokeMode()
        => Array.IndexOf(OS.GetCmdlineArgs(), "--smoke") >= 0 || Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke") >= 0;

    public static bool IsBindableKey(string key) => !string.IsNullOrEmpty(key) && Array.IndexOf(BindableKeys, key) >= 0;

    /// <summary>Default hotkey from data/skills.json, normalised ("10" -> "0"). Empty for non-castable skills.</summary>
    public static string DefaultSkillKey(SkillDef def)
    {
        if (def == null) return "";
        string k = def.Key ?? "";
        if (k == "10") k = "0";
        return IsBindableKey(k) ? k : "";
    }

    /// <summary>Effective hotkey for a skill: user binding if set, otherwise the data default.</summary>
    public static string SkillKey(SkillDef def)
    {
        if (def == null) return "";
        if (SkillKeys.TryGetValue(def.Id, out string k) && IsBindableKey(k)) return k;
        return DefaultSkillKey(def);
    }

    public static string SkillKey(string skillId)
        => !string.IsNullOrEmpty(skillId) && DataRegistry.SkillMap.TryGetValue(skillId, out var def) ? SkillKey(def) : "";

    /// <summary>
    /// Rebinds a skill to <paramref name="newKey"/>. If another skill of the same class already uses
    /// that key the two skills swap hotkeys, so no skill becomes unreachable.
    /// </summary>
    public static void BindSkillKey(string classId, string skillId, string newKey, bool persist = true)
    {
        if (!IsBindableKey(newKey)) return;
        if (string.IsNullOrEmpty(skillId) || !DataRegistry.SkillMap.TryGetValue(skillId, out var def)) return;
        if (!DataRegistry.IsCastable(def)) return;
        string oldKey = SkillKey(def);
        if (oldKey == newKey) return;
        string cid = string.IsNullOrEmpty(classId) ? def.ClassId : classId;
        foreach (var other in DataRegistry.ActiveSkills(cid))
        {
            if (other == null || other.Id == def.Id) continue;
            if (SkillKey(other) == newKey)
            {
                if (!string.IsNullOrEmpty(oldKey)) SkillKeys[other.Id] = oldKey;
                else SkillKeys.Remove(other.Id);
                break;
            }
        }
        SkillKeys[def.Id] = newKey;
        if (persist) Save();
    }

    /// <summary>Drops bindings for unknown / non-castable skills or unsupported key labels.</summary>
    public static void ValidateSkillKeys()
    {
        var bad = new List<string>();
        foreach (var kv in SkillKeys)
        {
            if (string.IsNullOrEmpty(kv.Key) || !IsBindableKey(kv.Value)) { bad.Add(kv.Key); continue; }
            if (!DataRegistry.SkillMap.TryGetValue(kv.Key, out var def) || !DataRegistry.IsCastable(def)) bad.Add(kv.Key);
        }
        foreach (var id in bad) SkillKeys.Remove(id);
    }

    public static void ResetSkillKeys(bool persist = true)
    {
        SkillKeys.Clear();
        if (persist) Save();
    }

    public static void Load()
    {
        SkillKeys.Clear();
        var cf = new ConfigFile();
        if (cf.Load(Path) != Error.Ok) return;
        MusicVolume = Mathf.Clamp((float)cf.GetValue("audio", "music", MusicVolume), 0f, 1f);
        SfxVolume = Mathf.Clamp((float)cf.GetValue("audio", "sfx", SfxVolume), 0f, 1f);
        Fullscreen = (bool)cf.GetValue("display", "fullscreen", Fullscreen);
        AutoPotion = (bool)cf.GetValue("gameplay", "auto_potion", AutoPotion);
        LastSlot = Mathf.Clamp((int)cf.GetValue("gameplay", "last_slot", LastSlot), 0, 2);
        if (cf.HasSection("hotkeys"))
        {
            var keys = cf.GetSectionKeys("hotkeys");
            if (keys != null)
            {
                foreach (var id in keys)
                {
                    string v = (string)cf.GetValue("hotkeys", id, "");
                    if (!string.IsNullOrEmpty(id) && IsBindableKey(v)) SkillKeys[id] = v;
                }
            }
        }
        // Smoke tests use isolated saves; always start them from default hotkeys.
        if (IsSmokeMode()) SkillKeys.Clear();
    }

    public static void Save()
    {
        // Smoke tests use isolated saves and must never touch the player's real settings.cfg.
        if (IsSmokeMode()) return;
        var cf = new ConfigFile();
        cf.SetValue("audio", "music", MusicVolume);
        cf.SetValue("audio", "sfx", SfxVolume);
        cf.SetValue("display", "fullscreen", Fullscreen);
        cf.SetValue("gameplay", "auto_potion", AutoPotion);
        cf.SetValue("gameplay", "last_slot", LastSlot);
        foreach (var kv in SkillKeys)
            if (!string.IsNullOrEmpty(kv.Key) && IsBindableKey(kv.Value))
                cf.SetValue("hotkeys", kv.Key, kv.Value);
        cf.Save(Path);
    }

    public static void ApplyAudio()
    {
        AudioManager.I?.SetBusLinear("Music", MusicVolume);
        AudioManager.I?.SetBusLinear("Sfx", SfxVolume);
    }

    public static void ApplyWindow()
    {
        if (DisplayServer.GetName() == "headless") return;
        var want = Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() != want) DisplayServer.WindowSetMode(want);
        // Fullscreen now renders at the monitor's native resolution (e.g. 1920x1080) and
        // canvas_items + aspect "ignore" stretches the canvas to fill the whole screen.
        if (!Fullscreen && DisplayServer.WindowGetSize() != new Vector2I(1280, 720))
            DisplayServer.WindowSetSize(new Vector2I(1280, 720));
    }
}
