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

public class SpecialEffectDef
{
    public string Id;
    public string Name;
    /// <summary>onhit | onhurt | onkill | passive</summary>
    public string Trigger = "passive";
    public float Chance = 100f;
    /// <summary>nova | explosive_shots | extra_projectile | pierce_shots | heal_onkill</summary>
    public string Effect;
    public string DamageType = "physical";
    public float Base;
    public float PerLevel;
    public float Radius;
    public float Value;
    public string Desc;
}

public class UniqueDef
{
    public string Id;
    public string Name;
    public string Base;
    public int ReqLevel;
    public float Weight;
    public Dictionary<string, float> Mods;
    public string Flavor;
    public string SetId;
    public string ClassReq;
    public List<SpecialEffectDef> Specials = new();
}

public class UniquesFile { public List<UniqueDef> Uniques; }

public class SetBonusDef
{
    public int Pieces = 2;
    public Dictionary<string, float> Mods;
    public List<SpecialEffectDef> Specials = new();
}

public class SetDef
{
    public string Id;
    public string Name;
    public string ClassReq;
    public List<string> Pieces = new();
    public List<SetBonusDef> Bonuses = new();
}

public class SetsFile { public List<SetDef> Sets; }

public class GemDef
{
    public string Id;
    public string Name;
    public string Color = "#ffffff";
    public float Weight = 100f;
    public string Desc;
    public Dictionary<string, float> Mods;
}

public class GemDropDef
{
    public float Normal = 0.04f;
    public float Elite = 0.25f;
    public float DepthPerLevel = 0.004f;
    public int BossMin = 2;
    public int BossMax = 3;
}

public class GemsFile
{
    public GemDropDef Drop;
    public List<GemDef> Gems;
}

public class RunewordDef
{
    public string Id;
    public string Name;
    public List<string> Runes = new();
    public List<string> Slots = new();
    public string Desc;
    public Dictionary<string, float> Mods;
    public List<SpecialEffectDef> Specials = new();
}

public class RunewordsFile { public List<RunewordDef> Runewords; }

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

public class FloorModifierDef
{
    public string Id;
    public string Name;
    public string Color = "#c8a860";
    public string Desc;
    public float FireDmgPct, ColdDmgPct, LightningDmgPct, PoisonDmgPct;
    public float ResAll, DodgeChance, ManaCostPct, MoveSpeedPct, MagicFind, GoldFind, CritChance;
    public float MonsterHpMul = 1f, MonsterDmgMul = 1f, MonsterSpeedMul = 1f, MonsterArmorMul = 1f;
    public float EliteBonus, DropBonusPct, HealOnKillPct, XpMul = 1f, FreezeBonus, PotionBonusPct;
}

public class ModifiersFile { public List<FloorModifierDef> Modifiers; }

/// <summary>Open-world bounty champion definition (data/encounters.json). Killing one yields a reward
/// and unlocks the sealed vault of the same region.</summary>
public class BountyDef
{
    public string Id;
    public string Name;
    public string Monster = "skeleton";
    public string Color = "#ffb040";
    public string Desc;
    public int MinDepth = 2;
    public float Weight = 100f;
    public int Gold = 20;
    public int Embers = 8;
    public int Gems = 1;
    public float PotionChance = 0.5f;
}

/// <summary>Sealed vault reward configuration (data/encounters.json).</summary>
public class VaultDef
{
    public string Name = "秘藏宝库";
    public string Color = "#ffd45a";
    public string Desc;
    public int Gold = 60;
    public int GoldPerDepth = 10;
    public int Embers = 25;
    public int EmbersPerDepth = 4;
    public int Potions = 1;
    public int ItemIlvlBonus = 3;
    public float MagicFind = 120f;
}

public class EncountersFile
{
    public List<BountyDef> Bounties;
    public VaultDef Vault;
}
public class RelicDef
{
    public string Id;
    public string Name;
    public string Color = "#c8a860";
    public string Desc;
    public Dictionary<string, float> Mods;
}

public class RelicsFile { public List<RelicDef> Relics; }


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
    public SocketDef Socket;
}

public class SocketDef
{
    public int Gold = 60;
    public int Embers = 12;
    public int GoldPerIlvl = 5;
    public int EmbersPerIlvl = 1;
    public int MaxNormal = 1;
    public int MaxMagic = 2;
    public int MaxRare = 3;
    public int MaxUnique = 2;
    public int UnsocketGoldPerGem = 15;
}

// ---------------------------------------------------------------- story DTOs

public class ChapterDef
{
    public int Id;
    public string Name;
    public int DepthMin;
    public int DepthMax;
    public string Boss;
    public string Intro;
    public string Outro;
}

public class GreetingDef
{
    public string Node;
    public System.Text.Json.JsonElement When;
}

public class NpcDef
{
    public string Id;
    public string Name;
    public string Title;
    public string Sprite;
    public int Slot;
    public float Chance = 1f;
    public int DepthMin = 1;
    public int DepthMax = 0;
    public int[] Chapters;
    public string[] Classes;
    public string Shop;
    public List<GreetingDef> Greeting = new();
}

public class WanderDef
{
    public string Npc;
    public float Chance = 1f;
    public int MinDepth = 1;
}

public class SpawnRuleDef
{
    public int ChapterMin = 1;
    public int ChapterMax = 99;
    public string Main;
    public List<WanderDef> Wander = new();
}

public class ObjectiveDef
{
    /// <summary>talk | boss | depth | kill | craft | socket | equip | skill | level | shop_buy</summary>
    public string Type;
    public string Target;
    public int MinDepth;
    public int Count = 1;
    public string Desc;
    // equip / skill / kill extras
    public string SetId;
    public string Slot;
    public string Rarity;
    public string Tree;
}

public class RewardItemDef
{
    /// <summary>random | unique | random_unique</summary>
    public string Kind = "random";
    public string Rarity;
    public int Ilvl;
    public int DepthOffset;
    public int Count = 1;
    public string UniqueId;
}

public class RewardDef
{
    public int Xp;
    public int Gold;
    public int Embers;
    public int Potions;
    public int SkillPoints;
    public int StatPoints;
    public List<RewardItemDef> Items = new();
    public List<string> Uniques = new();
}

public class QuestDef
{
    public string Id;
    public string Name;
    /// <summary>main | side | class</summary>
    public string Type = "side";
    public string Giver;
    public string Turnin;
    public int Chapter = 1;
    public string ClassReq;
    public List<string> Requires = new();
    public string Summary;
    public string Desc;
    public bool AutoComplete;
    public List<ObjectiveDef> Objectives = new();
    public RewardDef Rewards = new();
    public string AcceptText;
    public string ProgressText;
    public string DoneText;
}

public class DialogueActionDef
{
    public string Type;
    public string Id;
    public string Npc;
    public string Value;
}

public class DialogueOptionDef
{
    public string Text;
    public string Next;
    public System.Text.Json.JsonElement When;
    public List<DialogueActionDef> Actions = new();
}

public class DialogueNodeDef
{
    public string Speaker;
    public string Text;
    public string Next;
    public List<DialogueOptionDef> Options = new();
    public List<DialogueActionDef> Actions = new();
    public bool Once;
}

public class ShopItemDef
{
    public string Id;
    public string Name;
    public string Desc;
    public int Price;
    /// <summary>potion | embers | item</summary>
    public string Kind = "item";
    public int Amount;
    public string Rarity;
    public int DepthOffset;
}

public class ShopDef
{
    public string Id;
    public string Name;
    public int RefreshCost = 25;
    public List<ShopItemDef> Items = new();
}

public class StoryFile
{
    public List<ChapterDef> Chapters = new();
    public List<NpcDef> Npcs = new();
    public List<SpawnRuleDef> SpawnRules = new();
    public List<QuestDef> Quests = new();
    public Dictionary<string, ShopDef> Shops = new();
    public Dictionary<string, DialogueNodeDef> Dialogues = new();
}

// ---------------------------------------------------------------- difficulty / achievements / drops DTOs

public class DifficultyDef
{
    public string Id;
    public string Name;
    public int Order;
    /// <summary>Difficulty id that must be cleared to unlock this one ("" = unlocked by default).</summary>
    public string Unlock;
    public string UnlockText;
    public string Desc;
    public float MonsterHp = 1f, MonsterDmg = 1f, MonsterDefense = 1f, MonsterXp = 1f, MonsterResist = 0f;
    public float EliteHp = 1f, EliteDmg = 1f, BossHp = 1f, BossDmg = 1f;
    public float DropChance = 1f, Gold = 1f, MagicFindBonus = 0f, RareBonus = 1f, UniqueBonus = 1f;
    public string Color = "#d8d4c8";
}

public class DifficultiesFile { public List<DifficultyDef> Difficulties; }

public class AchievementRewardDef
{
    public int Gold;
    public int Embers;
}

public class AchievementDef
{
    public string Id;
    public string Category = "combat";
    public string Name;
    public string Desc;
    /// <summary>counter (accumulate) | max (highest value) | flag (binary)</summary>
    public string Kind = "counter";
    public string Event;
    public string Param;
    public int Target = 1;
    public AchievementRewardDef Reward;
}

public class AchievementsFile { public List<AchievementDef> Achievements; }

// ---------------------------------------------------------------- registry

public static class DataRegistry
{
    public static Dictionary<string, ItemBaseDef> Bases = new();
    public static List<ItemBaseDef> BaseList = new();
    public static Dictionary<string, AffixDef> Affixes = new();
    public static List<AffixDef> AffixList = new();
    public static List<UniqueDef> Uniques = new();
    public static Dictionary<string, UniqueDef> UniqueMap = new();
    public static List<SetDef> Sets = new();
    public static Dictionary<string, SetDef> SetMap = new();
    public static Dictionary<string, GemDef> GemMap = new();
    public static List<GemDef> GemList = new();
    public static GemDropDef GemDrop = new();
    public static List<RunewordDef> Runewords = new();
    public static Dictionary<string, RunewordDef> RunewordMap = new();
    public static Dictionary<string, MonsterDef> Monsters = new();
    public static List<SkillDef> Skills = new();
    public static Dictionary<string, SkillDef> SkillMap = new();
    /// <summary>Maps a physical hotkey (Key1..Key9/Key0) to its skill index in <see cref="Skills"/>.</summary>
    public static readonly Dictionary<Key, int> SkillIndexByKey = new();
    public static NamesDef Names = new();
    public static Dictionary<string, ActorMeta> Actors = new();
    public static Dictionary<string, int> IconIndex = new();
    public static CraftingDefs Crafting = new();
    public static StoryFile StoryData = new();
    public static List<DifficultyDef> Difficulties = new();
    public static Dictionary<string, DifficultyDef> DifficultyMap = new();
    public static List<FloorModifierDef> Modifiers = new();
    public static Dictionary<string, FloorModifierDef> ModifierMap = new();
    public static List<BountyDef> Bounties = new();
    public static Dictionary<string, BountyDef> BountyMap = new();
    public static VaultDef Vault = new();
    public static List<RelicDef> Relics = new();
    public static Dictionary<string, RelicDef> RelicMap = new();
    public static List<AchievementDef> Achievements = new();
    public static Dictionary<string, AchievementDef> AchievementMap = new();
    public static Dictionary<string, NpcDef> NpcMap = new();
    public static Dictionary<string, QuestDef> QuestMap = new();
    public static Dictionary<string, ChapterDef> ChapterMap = new();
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

    public static GemDef Gem(string id)
        => id != null && GemMap.TryGetValue(id, out var g) ? g : null;

    public static RunewordDef Runeword(string id)
        => id != null && RunewordMap.TryGetValue(id, out var rw) ? rw : null;

    /// <summary>Returns the runeword whose rune sequence exactly matches the item's socketed runes and slot, or null.</summary>
    public static RunewordDef MatchRuneword(ItemInstance item)
    {
        if (item == null || item.Socketed == null || item.Socketed.Count == 0) return null;
        string slot = item.Slot;
        foreach (var rw in Runewords)
        {
            if (rw == null || rw.Runes == null || rw.Runes.Count != item.Socketed.Count) continue;
            if (rw.Slots != null && rw.Slots.Count > 0)
            {
                bool slotOk = false;
                foreach (var sl in rw.Slots) if (sl == slot) { slotOk = true; break; }
                if (!slotOk) continue;
            }
            bool match = true;
            for (int i = 0; i < rw.Runes.Count; i++)
                if (rw.Runes[i] != item.Socketed[i]) { match = false; break; }
            if (match) return rw;
        }
        return null;
    }

    public static FloorModifierDef Modifier(string id)
        => id != null && ModifierMap.TryGetValue(id, out var m) ? m : null;

    public static BountyDef Bounty(string id)
        => id != null && BountyMap.TryGetValue(id, out var b) ? b : null;

    /// <summary>Picks a weighted bounty eligible at the given depth with the supplied (sub) rng.</summary>
    public static BountyDef PickBounty(int depth, Rng rng)
    {
        if (rng == null) return null;
        var cands = new List<BountyDef>();
        var ws = new List<float>();
        foreach (var b in Bounties)
        {
            if (b == null || b.Weight <= 0f || b.MinDepth > depth) continue;
            if (!Monsters.ContainsKey(b.Monster ?? "")) continue;
            cands.Add(b);
            ws.Add(b.Weight);
        }
        if (cands.Count == 0) return null;
        return cands[rng.Weighted(ws)];
    }

    public static RelicDef Relic(string id)
        => id != null && RelicMap.TryGetValue(id, out var r) ? r : null;

    public static SetDef SetFor(string id)
        => id != null && SetMap.TryGetValue(id, out var st) ? st : null;

    public static bool ClassAllows(UniqueDef u, string classId)
        => u == null || string.IsNullOrEmpty(u.ClassReq) || string.IsNullOrEmpty(classId) || u.ClassReq == classId;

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
        UniqueMap.Clear();
        foreach (var u in Uniques) UniqueMap[u.Id] = u;
        Sets = LoadJson<SetsFile>("res://data/sets.json").Sets;
        SetMap.Clear();
        foreach (var st in Sets) SetMap[st.Id] = st;
        var gf = LoadJson<GemsFile>("res://data/gems.json");
        GemList = gf.Gems ?? new List<GemDef>();
        GemMap.Clear();
        foreach (var g in GemList) GemMap[g.Id] = g;
        GemDrop = gf.Drop ?? new GemDropDef();
        Runewords = LoadJson<RunewordsFile>("res://data/runewords.json").Runewords ?? new List<RunewordDef>();
        RunewordMap.Clear();
        foreach (var rw in Runewords) RunewordMap[rw.Id] = rw;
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
        StoryData = LoadJson<StoryFile>("res://data/story.json");
        Difficulties = LoadJson<DifficultiesFile>("res://data/difficulty.json").Difficulties ?? new List<DifficultyDef>();
        Difficulties.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
        DifficultyMap.Clear();
        foreach (var d in Difficulties) DifficultyMap[d.Id] = d;
        Modifiers = LoadJson<ModifiersFile>("res://data/modifiers.json")?.Modifiers ?? new List<FloorModifierDef>();
        ModifierMap.Clear();
        foreach (var fm in Modifiers) if (fm != null && !string.IsNullOrEmpty(fm.Id)) ModifierMap[fm.Id] = fm;
        var enc = LoadJson<EncountersFile>("res://data/encounters.json");
        Bounties = enc?.Bounties ?? new List<BountyDef>();
        BountyMap.Clear();
        foreach (var b in Bounties) if (b != null && !string.IsNullOrEmpty(b.Id)) BountyMap[b.Id] = b;
        Vault = enc?.Vault ?? new VaultDef();
        Relics = LoadJson<RelicsFile>("res://data/relics.json")?.Relics ?? new List<RelicDef>();
        RelicMap.Clear();
        foreach (var rl in Relics) if (rl != null && !string.IsNullOrEmpty(rl.Id)) RelicMap[rl.Id] = rl;
        Achievements = LoadJson<AchievementsFile>("res://data/achievements.json").Achievements ?? new List<AchievementDef>();
        AchievementMap.Clear();
        foreach (var a in Achievements) AchievementMap[a.Id] = a;
        NpcMap.Clear();
        foreach (var n in StoryData.Npcs ?? new List<NpcDef>()) NpcMap[n.Id] = n;
        QuestMap.Clear();
        foreach (var q in StoryData.Quests ?? new List<QuestDef>()) QuestMap[q.Id] = q;
        ChapterMap.Clear();
        foreach (var ch in StoryData.Chapters ?? new List<ChapterDef>()) ChapterMap[ch.Id.ToString()] = ch;
    }

    public static NpcDef Npc(string id) => id != null && NpcMap.TryGetValue(id, out var n) ? n : null;
    public static QuestDef Quest(string id) => id != null && QuestMap.TryGetValue(id, out var q) ? q : null;
    public static ChapterDef Chapter(int id) => ChapterMap.TryGetValue(id.ToString(), out var c) ? c : null;
    public static DialogueNodeDef Dialogue(string id) => id != null && StoryData.Dialogues != null && StoryData.Dialogues.TryGetValue(id, out var n) ? n : null;

    public static DifficultyDef DifficultyFor(string id)
    {
        if (!string.IsNullOrEmpty(id) && DifficultyMap.TryGetValue(id, out var d)) return d;
        return Difficulties.Count > 0 ? Difficulties[0] : new DifficultyDef { Id = "normal", Name = "普通" };
    }

    public static AchievementDef Achievement(string id) => id != null && AchievementMap.TryGetValue(id, out var a) ? a : null;

    public static DifficultyDef NextDifficulty(string id)
    {
        for (int i = 0; i < Difficulties.Count - 1; i++)
            if (Difficulties[i].Id == id) return Difficulties[i + 1];
        return null;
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

    /// <summary>
    /// Global index into <see cref="Skills"/> for the given class hotkey string ("1".."9","0","F1".."F8"), or -1.
    /// Honours user hotkey bindings from <see cref="GameSettings.SkillKeys"/> and falls back to the data defaults.
    /// </summary>
    public static int ActiveIndexForKey(string classId, string key)
    {
        if (string.IsNullOrEmpty(key)) return -1;
        string cid = string.IsNullOrEmpty(classId) ? "warrior" : classId;
        // Effective key = user binding or data default. Do NOT fall back to the static data map:
        // after a skill is rebound to another key, its old key must stop casting it.
        foreach (var def in ActiveSkills(cid))
        {
            if (def == null || GameSettings.SkillKey(def) != key) continue;
            if (SkillIndexMap.TryGetValue(def.Id, out int idx)) return idx;
        }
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
        "F1" => Key.F1, "F2" => Key.F2, "F3" => Key.F3, "F4" => Key.F4,
        "F5" => Key.F5, "F6" => Key.F6, "F7" => Key.F7, "F8" => Key.F8,
        _ => Key.None,
    };

    public static string KeyToString(Key k) => k switch
    {
        Key.Key0 => "0", Key.Key1 => "1", Key.Key2 => "2", Key.Key3 => "3", Key.Key4 => "4",
        Key.Key5 => "5", Key.Key6 => "6", Key.Key7 => "7", Key.Key8 => "8", Key.Key9 => "9",
        Key.F1 => "F1", Key.F2 => "F2", Key.F3 => "F3", Key.F4 => "F4",
        Key.F5 => "F5", Key.F6 => "F6", Key.F7 => "F7", Key.F8 => "F8",
        _ => null,
    };
}
