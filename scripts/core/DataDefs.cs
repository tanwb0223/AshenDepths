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

public class SkillDef
{
    public string Id;
    public string Name;
    public string Icon;
    public string Key;
    public string Desc;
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
        var sf = LoadJson<SkillsFile>("res://data/skills.json");
        Skills = sf.Skills;
        SkillIndexByKey.Clear();
        for (int i = 0; i < Skills.Count; i++)
        {
            SkillMap[Skills[i].Id] = Skills[i];
            var key = KeyFromString(Skills[i].Key);
            if (key != Key.None) SkillIndexByKey[key] = i;
        }
        Names = LoadJson<NamesDef>("res://data/names.json");
        Actors = LoadJson<Dictionary<string, ActorMeta>>("res://art/actors/actors.json");
        IconIndex = LoadJson<Dictionary<string, int>>("res://art/items/items.json");
        Crafting = LoadJson<CraftingDefs>("res://data/crafting.json");
    }

    private static Key KeyFromString(string s) => s switch
    {
        "0" => Key.Key0, "1" => Key.Key1, "2" => Key.Key2, "3" => Key.Key3, "4" => Key.Key4,
        "5" => Key.Key5, "6" => Key.Key6, "7" => Key.Key7, "8" => Key.Key8, "9" => Key.Key9,
        _ => Key.None,
    };
}
