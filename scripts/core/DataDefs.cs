using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace AshenDepths;

// ---------------------------------------------------------------- data DTOs

public class ItemBaseDef
{
    public string Id;
    public string Name;
    public string Slot;
    public string Icon;
    public int Tier;
    public int ReqLevel;
    public int Value;
    public int DmgMin;
    public int DmgMax;
    public float Aps;
    public string WeaponType;
    public int Block;
    public Dictionary<string, float> Mods;
    public bool IsWeapon => DmgMax > 0;
}

public class ItemsFile { public List<ItemBaseDef> Bases; }

public class AffixTier { public int Ilvl; public float Min; public float Max; public float Weight; }

public class AffixDef
{
    public string Id;
    public string Kind;
    public string Name;
    public string Group;
    public string Stat;
    public string[] Slots;
    public AffixTier[] Tiers;
}

public class AffixesFile { public List<AffixDef> Affixes; }

public class UniqueDef
{
    public string Id;
    public string Name;
    public string Base;
    public int ReqLevel;
    public float Weight;
    public Dictionary<string, float> Mods;
    public string Flavor;
}

public class UniquesFile { public List<UniqueDef> Uniques; }

public class MonsterDef
{
    public string Id;
    public string Name;
    public string Sprite;
    public string Ai;
    public float Hp;
    public float DmgMin;
    public float DmgMax;
    public float Armor;
    public float Speed;
    public float AttackRange;
    public float AttackCd;
    public float Aggro;
    public int Xp;
    public float Size;
    public string DmgType;
    public bool Ranged;
    public bool Boss;
    public float ProjSpeed;
    public float KeepDist;
    public float Weight;
    public int MinDepth;
    public string SfxHit;
    public Dictionary<string, float> Resist;
    /// <summary>Optional hexagonal tint applied to the sprite (boss variants).</summary>
    public string Tint;
    public float SlamRadius;
    public float SlamMul;
    /// <summary>Optional monster id summoned by phase transitions (empty = skeleton/ghoul alternation).</summary>
    public string AddId;
    /// <summary>Seconds between boss projectile volleys (0 = none).</summary>
    public float VolleyInterval;
}

public class MonstersFile { public List<MonsterDef> Monsters; }

public class SkillSynergyDef
{
    public string Skill;
    public float PerRank;
}

public class ClassTreeDef
{
    public string Id;
    public string Name;
    public string Color = "#c8a860";
}

public class ClassDef
{
    public string Id;
    public string Name;
    public string Archetype;
    public string PrimaryStat;
    public string Desc;
    public int BaseStr = 10, BaseDex = 10, BaseVit = 10, BaseEnergy = 10;
    public int HpPerLevel = 8;
    public int MpPerLevel = 2;
    public string StarterSkill;
    public List<ClassTreeDef> Trees = new();
    public string TreeColor(string treeId)
    {
        foreach (var t in Trees) if (t.Id == treeId) return t.Color;
        return "#c8a860";
    }
    public string TreeName(string treeId)
    {
        foreach (var t in Trees) if (t.Id == treeId) return t.Name;
        return treeId;
    }
}

public class ClassesFile { public List<ClassDef> Classes; }

public class SkillDef
{
    public string Id;
    public string Name;
    public string Icon;
    public string Key;
    public string Desc;
    // legacy fields (kept for compatibility with older data / generic primitives)
    public string Type;
    public string Sfx;
    public float MpCost;
    public float Cooldown;
    public float Base;
    public float PerLevel;
    public float Radius;
    public float Arc;
    public float Speed;
    public float Duration;
    public float Tick;
    public int UnlockLevel;

    // ---- class / skill-tree extension (v3) ----
    public string ClassId;
    public string Tree;
    public int Row;
    /// <summary>active | passive | aura | summon</summary>
    public string Kind = "active";
    public int MaxRank = 20;
    public int ReqLevel = 1;
    public string[] Prereq;
    public List<SkillSynergyDef> Synergies = new();
    public string DamageType = "physical";
    /// <summary>weapon | spell | none</summary>
    public string Scale = "none";
    public float WeaponCoeff;
    /// <summary>Effect engine: melee_strike, melee_arc, leap, projectile, beam, nova, ground_aoe, whirlwind, teleport, debuff_aoe, summon, dash.</summary>
    public string Effect;
    public int Hits = 1;
    public int Count = 1;
    public float Spread;
    public float Distance;
    public float Range;
    public float Delay;
    public float Stun;
    public float Slow;
    public float Knockback;
    public bool Fear;
    public float WeakenPct;
    public bool Pierce;
    public bool Homing;
    public bool UsesAr;
    public bool Burst;
    public string SummonKind;
    public string Sprite;
    public float DefenseBuffPct;
    public bool DefenseZero;
    public bool Frenzy;
    public Dictionary<string, float> Passive;
    public Dictionary<string, Dictionary<string, float>> PassiveWeapon;
}

public class SkillsFile { public List<SkillDef> Skills; }

public class NamesDef
{
    public string[] RarePrefixes;
    public string[] RareSuffixes;
    public string[] ElitePrefixes;
    public string[] EliteIds;
    public string[] EliteColors;
}

public class ActorMeta
{
    public int Cell;
    public int Cols;
    public int Rows;
    public int[] Walk;
    public int[] Attack;
    public string[] Dirs;
}

// ---------------------------------------------------------------- crafting DTOs

public class CraftCostDef
{
    public int Gold;
    public int Embers;
    public int GoldPerIlvl;
    public int EmbersPerIlvl;
}

public class CubeRecipeDef
{
    public string Id;
    public string Name;
    /// <summary>rarity_to_unique | same_base_upgrade</summary>
    public string Kind;
    public string Slot;
    public string Rarity;
    public int Count = 3;
    public string ResultRarity;
}

public class CraftingDefs
{
    public Dictionary<string, int> Salvage;
    public float SalvagePerIlvl = 0.2f;
    public CraftCostDef UpgradeMagic;
    public CraftCostDef UpgradeRare;
    public CraftCostDef Reroll;
    public CraftCostDef ForgeUnique;
    public List<CubeRecipeDef> CubeRecipes = new();
}

// ---------------------------------------------------------------- registry

public static class DataRegistry
{
    public static Dictionary<string, ItemBaseDef> Bases = new();
    public static List<ItemBaseDef> BaseList = new();
    public static Dictionary<string, AffixDef> Affixes = new();
    public static List<AffixDef> AffixList = new();
    public static List<UniqueDef> Uniques = new();
    public static Dictionary<string, MonsterDef> Monsters = new();
    public static List<SkillDef> Skills = new();
    public static Dictionary<string, SkillDef> SkillMap = new();
    /// <summary>Maps a physical hotkey (Key1..Key9/Key0) to its skill index in <see cref="Skills"/>.</summary>
    public static readonly Dictionary<Key, int> SkillIndexByKey = new();
    public static NamesDef Names = new();
    public static Dictionary<string, ActorMeta> Actors = new();
    public static Dictionary<string, int> IconIndex = new();
    public static CraftingDefs Crafting = new();
    public static List<ClassDef> Classes = new();
    public static Dictionary<string, ClassDef> ClassMap = new();
    public static Dictionary<string, List<SkillDef>> SkillsByClass = new();
    public static Dictionary<string, Dictionary<string, List<SkillDef>>> SkillsByClassTree = new();
    public static Dictionary<string, List<SkillDef>> ActiveSkillsByClass = new();
    public static Dictionary<string, Dictionary<string, int>> ActiveIndexByClassKey = new();
    public static Dictionary<string, int> SkillIndexMap = new();
    public static bool Loaded;

    private static readonly JsonSerializerOptions Opts = new()
    {
        IncludeFields = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static T LoadJson<T>(string resPath)
    {
        string text = Godot.FileAccess.GetFileAsString(resPath);
        if (string.IsNullOrEmpty(text)) throw new Exception("Missing data file: " + resPath);
        return JsonSerializer.Deserialize<T>(text, Opts);
    }

    public static void EnsureLoaded()
    {
        if (Loaded) return;
        Loaded = true;
        foreach (var b in LoadJson<ItemsFile>("res://data/items.json").Bases)
        {
            Bases[b.Id] = b;
            BaseList.Add(b);
        }
        foreach (var a in LoadJson<AffixesFile>("res://data/affixes.json").Affixes)
        {
            Affixes[a.Id] = a;
            AffixList.Add(a);
        }
        Uniques = LoadJson<UniquesFile>("res://data/uniques.json").Uniques;
        foreach (var m in LoadJson<MonstersFile>("res://data/monsters.json").Monsters)
            Monsters[m.Id] = m;
        Classes = LoadJson<ClassesFile>("res://data/classes.json").Classes;
        ClassMap.Clear();
        foreach (var c in Classes) ClassMap[c.Id] = c;

        var sf = LoadJson<SkillsFile>("res://data/skills.json");
        Skills = sf.Skills;
        SkillIndexByKey.Clear();
        SkillMap.Clear();
        SkillIndexMap.Clear();
        SkillsByClass.Clear();
        SkillsByClassTree.Clear();
        ActiveSkillsByClass.Clear();
        ActiveIndexByClassKey.Clear();
        for (int i = 0; i < Skills.Count; i++)
        {
            var def = Skills[i];
            SkillMap[def.Id] = def;
            SkillIndexMap[def.Id] = i;
            if (string.IsNullOrEmpty(def.ClassId)) continue;
            if (!SkillsByClass.TryGetValue(def.ClassId, out var list))
            {
                list = new List<SkillDef>();
                SkillsByClass[def.ClassId] = list;
                SkillsByClassTree[def.ClassId] = new Dictionary<string, List<SkillDef>>();
            }
            list.Add(def);
            if (!SkillsByClassTree[def.ClassId].TryGetValue(def.Tree, out var tlist))
            {
                tlist = new List<SkillDef>();
                SkillsByClassTree[def.ClassId][def.Tree] = tlist;
            }
            tlist.Add(def);
        }
        foreach (var kv in SkillsByClassTree)
            foreach (var t in kv.Value.Values)
                t.Sort((a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.ReqLevel.CompareTo(b.ReqLevel));

        foreach (var cls in Classes)
        {
            var actives = new List<SkillDef>();
            var keyMap = new Dictionary<string, int>();
            if (SkillsByClass.TryGetValue(cls.Id, out var clsSkills))
            {
                foreach (var def in clsSkills)
                {
                    if (!IsCastable(def) || string.IsNullOrEmpty(def.Key)) continue;
                    actives.Add(def);
                }
            }
            actives.Sort((a, b) => KeyOrder(a.Key).CompareTo(KeyOrder(b.Key)));
            ActiveSkillsByClass[cls.Id] = actives;
            foreach (var def in actives)
                keyMap[def.Key] = SkillIndexMap[def.Id];
            ActiveIndexByClassKey[cls.Id] = keyMap;
        }
        Names = LoadJson<NamesDef>("res://data/names.json");
        Actors = LoadJson<Dictionary<string, ActorMeta>>("res://art/actors/actors.json");
        IconIndex = LoadJson<Dictionary<string, int>>("res://art/items/items.json");
        Crafting = LoadJson<CraftingDefs>("res://data/crafting.json");
    }

    private static int KeyOrder(string key) => int.TryParse(key, out int n) ? (n == 0 ? 10 : n) : 99;

    public static bool IsCastable(SkillDef def) => def != null && (def.Kind == "active" || def.Kind == "summon");

    public static ClassDef ClassFor(string classId)
    {
        if (!string.IsNullOrEmpty(classId) && ClassMap.TryGetValue(classId, out var c)) return c;
        return Classes.Count > 0 ? Classes[0] : null;
    }

    public static List<SkillDef> ClassSkills(string classId)
        => SkillsByClass.TryGetValue(classId, out var list) ? list : new List<SkillDef>();

    public static List<SkillDef> TreeSkills(string classId, string treeId)
        => SkillsByClassTree.TryGetValue(classId, out var map) && map.TryGetValue(treeId, out var list) ? list : new List<SkillDef>();

    public static List<SkillDef> ActiveSkills(string classId)
        => ActiveSkillsByClass.TryGetValue(classId, out var list) ? list : new List<SkillDef>();

    /// <summary>Global index into <see cref="Skills"/> for the given class hotkey string ("1".."9","0"), or -1.</summary>
    public static int ActiveIndexForKey(string classId, string key)
    {
        if (string.IsNullOrEmpty(key)) return -1;
        if (ActiveIndexByClassKey.TryGetValue(classId, out var map) && map.TryGetValue(key, out int idx)) return idx;
        if (string.IsNullOrEmpty(classId) && ActiveIndexByClassKey.TryGetValue("warrior", out var wmap) && wmap.TryGetValue(key, out idx)) return idx;
        return -1;
    }

    /// <summary>Synergy bonus in percent for a skill from invested points in its synergy partners.</summary>
    public static float SynergyPercent(SkillDef def, SaveData data)
    {
        if (def?.Synergies == null || data == null) return 0f;
        float total = 0f;
        foreach (var syn in def.Synergies)
        {
            if (syn == null || string.IsNullOrEmpty(syn.Skill)) continue;
            if (SkillMap.ContainsKey(syn.Skill))
                total += data.SkillLevel(syn.Skill) * syn.PerRank;
        }
        return total;
    }

    /// <summary>Whether a point can currently be invested in the skill (class, level, prerequisites, max rank).</summary>
    public static bool CanInvest(SaveData data, SkillDef def, out string reason)
    {
        reason = null;
        if (data == null || def == null) { reason = "无效技能"; return false; }
        if (!string.IsNullOrEmpty(def.ClassId) && def.ClassId != data.ClassId) { reason = "非本职业技能"; return false; }
        if (data.Level < def.ReqLevel) { reason = $"需要等级 {def.ReqLevel}"; return false; }
        int rank = data.SkillLevel(def.Id);
        if (rank >= (def.MaxRank > 0 ? def.MaxRank : 20)) { reason = "已达等级上限"; return false; }
        if (rank <= 0 && def.Prereq != null)
        {
            foreach (var p in def.Prereq)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (data.SkillLevel(p) <= 0)
                {
                    string pname = SkillMap.TryGetValue(p, out var pd) ? pd.Name : p;
                    reason = $"前置未满足：{pname}";
                    return false;
                }
            }
        }
        if (data.SkillPoints <= 0) { reason = "技能点不足"; return false; }
        return true;
    }

    /// <summary>Spends one skill point on a skill, returning true on success.</summary>
    public static bool InvestSkill(SaveData data, SkillDef def, out string reason)
    {
        if (!CanInvest(data, def, out reason)) return false;
        data.SkillPoints--;
        data.Skills[def.Id] = data.SkillLevel(def.Id) + 1;
        return true;
    }

    public static Key KeyFromString(string s) => s switch
    {
        "0" => Key.Key0, "1" => Key.Key1, "2" => Key.Key2, "3" => Key.Key3, "4" => Key.Key4,
        "5" => Key.Key5, "6" => Key.Key6, "7" => Key.Key7, "8" => Key.Key8, "9" => Key.Key9,
        _ => Key.None,
    };

    public static string KeyToString(Key k) => k switch
    {
        Key.Key0 => "0", Key.Key1 => "1", Key.Key2 => "2", Key.Key3 => "3", Key.Key4 => "4",
        Key.Key5 => "5", Key.Key6 => "6", Key.Key7 => "7", Key.Key8 => "8", Key.Key9 => "9",
        _ => null,
    };
}
