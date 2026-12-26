using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Godot;

namespace AshenDepths;

public enum ItemRarity { Normal, Magic, Rare, Unique }

public class AffixRoll
{
    public string Id;
    public int Tier;
    public float Value;
}

public class ItemInstance
{
    public string BaseId;
    public string Rarity = "normal";
    public string Name;
    public string UniqueId;
    public int Ilvl = 1;
    public int ReqLevel = 1;
    public List<AffixRoll> Affixes = new();
    public Dictionary<string, float> Mods = new();
    public string Flavor;
    /// <summary>Number of socket slots (D2-style sockets, added via crafting).</summary>
    public int SocketCount;
    /// <summary>Gem/rune ids socketed into this item (length &lt;= SocketCount).</summary>
    public List<string> Socketed = new();
    /// <summary>Active runeword id when the socketed runes match a runeword (see data/runewords.json).</summary>
    public string RunewordId;
    /// <summary>Forge enhancement level (0-5), added via Crafting.Enhance.</summary>
    public int Upgrade;
    public const int MaxUpgrade = 5;

    [JsonIgnore] public ItemBaseDef Base => DataRegistry.Bases[BaseId];
    [JsonIgnore] public string Slot => Base.Slot;
    [JsonIgnore] public ItemRarity RarityEnum => Rarity switch
    {
        "magic" => ItemRarity.Magic,
        "rare" => ItemRarity.Rare,
        "unique" => ItemRarity.Unique,
        _ => ItemRarity.Normal,
    };
    [JsonIgnore] public string BaseName => Base.Name;
    [JsonIgnore] public int IconIndex => DataRegistry.IconIndex.TryGetValue(Base.Icon, out int i) ? i : DataRegistry.IconIndex["unknown"];
    [JsonIgnore] public string DisplayName => (string.IsNullOrEmpty(Name) ? BaseName : Name) + (Upgrade > 0 ? $" +{Upgrade}" : "");
    [JsonIgnore] public string BaseDisplayName => string.IsNullOrEmpty(Name) ? BaseName : Name;
    [JsonIgnore] public bool IsWeapon => Base.IsWeapon;
    [JsonIgnore] public UniqueDef UniqueDef => !string.IsNullOrEmpty(UniqueId) && DataRegistry.UniqueMap.TryGetValue(UniqueId, out var u) ? u : null;
    [JsonIgnore] public string ClassReq => UniqueDef?.ClassReq ?? "";
    [JsonIgnore] public string SetId => UniqueDef?.SetId ?? "";
    [JsonIgnore] public RunewordDef Runeword => !string.IsNullOrEmpty(RunewordId) && DataRegistry.RunewordMap.TryGetValue(RunewordId, out var rw) ? rw : null;
    [JsonIgnore] public List<SpecialEffectDef> Specials
    {
        get
        {
            var u = UniqueDef?.Specials;
            var rw = Runeword?.Specials;
            if ((u == null || u.Count == 0) && (rw == null || rw.Count == 0)) return EmptySpecials;
            var list = new List<SpecialEffectDef>();
            if (u != null) list.AddRange(u);
            if (rw != null) list.AddRange(rw);
            return list;
        }
    }
    private static readonly List<SpecialEffectDef> EmptySpecials = new();

    [JsonIgnore] public Color RarityColor => RarityEnum switch
    {
        ItemRarity.Magic => new Color("#7c9cff"),
        ItemRarity.Rare => new Color("#ffd84a"),
        ItemRarity.Unique => new Color("#ff9a3c"),
        _ => new Color("#d8d4c8"),
    };

    /// <summary>Gold received when selling this item (based on base value, rarity and item level).</summary>
    [JsonIgnore] public int SellPrice
    {
        get
        {
            float mul = RarityEnum switch
            {
                ItemRarity.Magic => 2.2f,
                ItemRarity.Rare => 4.5f,
                ItemRarity.Unique => 9f,
                _ => 1f,
            };
            float socketMul = 1f + 0.08f * SocketCount + 0.15f * (Socketed?.Count ?? 0);
            if (!string.IsNullOrEmpty(RunewordId)) socketMul *= 1.5f;
            return Mathf.Max(1, Mathf.RoundToInt(Base.Value * mul * (1f + Mathf.Max(0, Ilvl - 1) * 0.04f) * socketMul));
        }
    }
}

public static class ItemGenerator
{
    public static Color RarityColor(ItemRarity r) => r switch
    {
        ItemRarity.Magic => new Color("#7c9cff"),
        ItemRarity.Rare => new Color("#ffd84a"),
        ItemRarity.Unique => new Color("#ff9a3c"),
        _ => new Color("#d8d4c8"),
    };

    public static string RarityName(ItemRarity r) => r switch
    {
        ItemRarity.Magic => "魔法",
        ItemRarity.Rare => "稀有",
        ItemRarity.Unique => "独特",
        _ => "普通",
    };

    public static string WeaponTypeName(string type) => type switch
    {
        "sword" => "剑",
        "dagger" => "匕首",
        "axe" => "斧",
        "mace" => "锤",
        "wand" => "法杖",
        "bow" => "弓",
        "javelin" => "标枪",
        "spear" => "长矛",
        "polearm" => "长柄",
        _ => "",
    };

    public static string WeaponTypeDesc(string type) => type switch
    {
        "sword" => "暴击伤害 +10%",
        "dagger" => "暴击几率 +5% · 攻击速度 +10%",
        "axe" => "伤害加成 +8%",
        "mace" => "伤害 +2 · 暴击伤害 +10%",
        "wand" => "法术强度 +6 · 法力回复 +0.5/秒",
        "bow" => "远程武器 · 伤害基于敏捷",
        "javelin" => "投掷/近战 · 伤害基于敏捷",
        "spear" => "长柄武器 · 伤害基于敏捷",
        "polearm" => "长柄武器 · 伤害基于力量",
        _ => "",
    };

    public static ItemInstance Create(string baseId, int ilvl, ItemRarity rarity, Rng rng)
    {
        var baseDef = DataRegistry.Bases[baseId];
        var item = new ItemInstance
        {
            BaseId = baseId,
            Rarity = rarity.ToString().ToLowerInvariant(),
            Ilvl = Math.Max(1, ilvl),
            ReqLevel = baseDef.ReqLevel,
        };
        foreach (var kv in baseDef.Mods ?? new Dictionary<string, float>()) item.Mods[kv.Key] = kv.Value;

        if (rarity == ItemRarity.Normal)
        {
            item.Name = baseDef.Name;
            return item;
        }

        var prefix = new List<AffixRoll>();
        var suffix = new List<AffixRoll>();
        if (rarity == ItemRarity.Magic)
        {
            var pre = RollAffix(baseDef, ilvl, rng, new HashSet<string>(), "prefix");
            if (pre != null) prefix.Add(pre);
            if (rng.Chance(0.55f))
            {
                var suf = RollAffix(baseDef, ilvl, rng, new HashSet<string>(prefix.ConvertAll(p => p.Id)), "suffix");
                if (suf != null) suffix.Add(suf);
            }
            if (prefix.Count == 0 && suffix.Count == 0)
            {
                var any = RollAffix(baseDef, ilvl, rng, new HashSet<string>(), null);
                if (any != null)
                {
                    if (DataRegistry.Affixes[any.Id].Kind == "prefix") prefix.Add(any);
                    else suffix.Add(any);
                }
            }
        }
        else if (rarity == ItemRarity.Rare)
        {
            int count = rng.Range(3, 4);
            var used = new HashSet<string>();
            var groups = new HashSet<string>();
            for (int i = 0; i < count; i++)
            {
                string wantKind = null;
                if (prefix.Count == 0) wantKind = "prefix";
                else if (suffix.Count == 0) wantKind = "suffix";
                var roll = RollAffix(baseDef, ilvl, rng, used, wantKind, groups);
                if (roll == null) roll = RollAffix(baseDef, ilvl, rng, used, null, groups);
                if (roll == null) break;
                used.Add(roll.Id);
                groups.Add(DataRegistry.Affixes[roll.Id].Group);
                if (DataRegistry.Affixes[roll.Id].Kind == "prefix") prefix.Add(roll); else suffix.Add(roll);
            }
        }

        item.Affixes.AddRange(prefix);
        item.Affixes.AddRange(suffix);
        foreach (var roll in item.Affixes)
        {
            if (roll == null || !DataRegistry.Affixes.TryGetValue(roll.Id, out var def) || def == null) continue;
            item.Mods[def.Stat] = GetMod(item.Mods, def.Stat) + roll.Value;
        }

        if (rarity == ItemRarity.Magic)
        {
            string name = baseDef.Name;
            if (prefix.Count > 0) name = DataRegistry.Affixes[prefix[0].Id].Name + name;
            if (suffix.Count > 0) name += "·" + DataRegistry.Affixes[suffix[0].Id].Name;
            item.Name = name;
            item.ReqLevel = Math.Max(baseDef.ReqLevel, ilvl - 1);
        }
        else if (rarity == ItemRarity.Rare)
        {
            var n = DataRegistry.Names;
            item.Name = rng.Pick(n.RarePrefixes) + rng.Pick(n.RareSuffixes);
            item.ReqLevel = Math.Max(baseDef.ReqLevel, ilvl - 1);
        }
        return item;
    }

    private static float GetMod(Dictionary<string, float> d, string key) => d.TryGetValue(key, out float v) ? v : 0f;

    private static bool SlotMatches(string[] slots, string slot)
    {
        if (slots == null) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == slot) return true;
            // affix tables use "shield" for the offhand slot
            if (slot == "offhand" && slots[i] == "shield") return true;
            if (slot == "shield" && slots[i] == "offhand") return true;
        }
        return false;
    }

    private static AffixRoll RollAffix(ItemBaseDef baseDef, int ilvl, Rng rng, HashSet<string> excludeIds, string wantKind = null, HashSet<string> excludeGroups = null)
    {
        var candidates = new List<AffixDef>();
        var weights = new List<float>();
        var tiers = new List<AffixTier>();
        foreach (var a in DataRegistry.AffixList)
        {
            if (a == null || a.Tiers == null) continue;
            if (excludeIds.Contains(a.Id)) continue;
            if (excludeGroups != null && excludeGroups.Contains(a.Group)) continue;
            if (wantKind != null && a.Kind != wantKind) continue;
            if (!SlotMatches(a.Slots, baseDef.Slot)) continue;
            AffixTier best = null;
            foreach (var t in a.Tiers)
                if (ilvl >= t.Ilvl && (best == null || t.Ilvl > best.Ilvl)) best = t;
            if (best == null) continue;
            candidates.Add(a);
            weights.Add(best.Weight);
            tiers.Add(best);
        }
        if (candidates.Count == 0) return null;
        int idx = rng.Weighted(weights);
        var chosen = candidates[idx];
        var tier = tiers[idx];
        int tierIndex = Array.IndexOf(chosen.Tiers, tier);
        float raw = rng.Range(tier.Min, tier.Max);
        float value = chosen.Stat is "hpRegen" or "mpRegen" ? MathF.Round(raw * 10f) / 10f : MathF.Round(raw);
        return new AffixRoll { Id = chosen.Id, Tier = tierIndex, Value = value };
    }

    public static ItemInstance MakeUnique(UniqueDef u, Rng rng)
    {
        var baseDef = DataRegistry.Bases[u.Base];
        var item = new ItemInstance
        {
            BaseId = u.Base,
            Rarity = "unique",
            Name = u.Name,
            UniqueId = u.Id,
            Ilvl = Math.Max(u.ReqLevel, 1),
            ReqLevel = Math.Max(baseDef.ReqLevel, u.ReqLevel),
            Flavor = u.Flavor,
        };
        foreach (var kv in baseDef.Mods ?? new Dictionary<string, float>()) item.Mods[kv.Key] = kv.Value;
        foreach (var kv in u.Mods ?? new Dictionary<string, float>()) item.Mods[kv.Key] = GetMod(item.Mods, kv.Key) + kv.Value;
        return item;
    }

    /// <summary>All unique definitions usable by the given base id (optionally limited by ilvl and class).</summary>
    public static List<UniqueDef> UniquesForBase(string baseId, int ilvl = -1, string classId = null)
    {
        var list = new List<UniqueDef>();
        foreach (var u in DataRegistry.Uniques)
        {
            if (u.Base != baseId) continue;
            if (ilvl >= 0 && u.ReqLevel > ilvl + 3) continue;
            if (!DataRegistry.ClassAllows(u, classId)) continue;
            list.Add(u);
        }
        return list;
    }

    public static List<UniqueDef> UniquesForSlot(string slot, int ilvl = -1, string classId = null)
    {
        // equipment slots use ring1/ring2 while bases (and uniques) use the base slot "ring";
        // normalize so callers like EndlessBossRewardSlot("ring1") actually find ring uniques.
        if (slot == "ring1" || slot == "ring2") slot = "ring";
        var list = new List<UniqueDef>();
        foreach (var u in DataRegistry.Uniques)
        {
            if (!DataRegistry.Bases.TryGetValue(u.Base, out var b) || b.Slot != slot) continue;
            if (ilvl >= 0 && u.ReqLevel > ilvl + 3) continue;
            if (!DataRegistry.ClassAllows(u, classId)) continue;
            list.Add(u);
        }
        return list;
    }

    public static ItemInstance CraftUniqueForBase(string baseId, int ilvl, Rng rng, string classId = null)
    {
        var cands = UniquesForBase(baseId, ilvl, classId);
        if (cands.Count == 0) cands = UniquesForBase(baseId, -1, classId);
        if (cands.Count == 0) return null;
        var ws = new List<float>();
        foreach (var u in cands) ws.Add(u.Weight <= 0f ? 1f : u.Weight);
        return MakeUnique(cands[rng.Weighted(ws)], rng);
    }

    public static ItemInstance RandomUniqueForSlot(string slot, int ilvl, Rng rng, string classId = null)
    {
        var cands = UniquesForSlot(slot, ilvl, classId);
        if (cands.Count == 0) cands = UniquesForSlot(slot, -1, classId);
        if (cands.Count == 0) return null;
        var ws = new List<float>();
        foreach (var u in cands) ws.Add(u.Weight <= 0f ? 1f : u.Weight);
        return MakeUnique(cands[rng.Weighted(ws)], rng);
    }

    /// <summary>Human-readable description of a special effect (used by tooltips).</summary>
    public static string SpecialDesc(SpecialEffectDef sp)
    {
        if (sp == null) return "";
        if (!string.IsNullOrEmpty(sp.Desc)) return sp.Desc;
        string trig = sp.Trigger switch { "onhit" => "命中时", "onhurt" => "受击时", "onkill" => "击杀时", _ => "" };
        return $"{sp.Name}：{trig}{(sp.Chance < 100f ? $" {sp.Chance:0.#}% 几率" : "")} {sp.Effect}";
    }

    /// <summary>Rolls a random item drop for a given item level.</summary>
    public static ItemInstance RandomDrop(int ilvl, Rng rng, float magicFind, bool bossBonus = false, string classId = null, bool elite = false)
    {
        var diff = Difficulty.Current;
        float mf = 1f + (magicFind + (diff?.MagicFindBonus ?? 0f)) / 100f;
        float wNormal = 100f;
        float wMagic = 44f * mf * (diff?.DropChance ?? 1f);
        float wRare = 12f * mf * (bossBonus ? 2.0f : 1f) * (diff?.RareBonus ?? 1f);
        float wUnique = 1.6f * mf * (bossBonus ? 2.5f : 1f) * (diff?.UniqueBonus ?? 1f);
        if (elite) wRare *= 1.25f;
        float roll = rng.Value * (wNormal + wMagic + wRare + wUnique);
        if (roll < wNormal) return Create(RandomBase(ilvl, rng), ilvl, ItemRarity.Normal, rng);
        roll -= wNormal;
        if (roll < wMagic) return Create(RandomBase(ilvl, rng), ilvl, ItemRarity.Magic, rng);
        roll -= wMagic;
        if (roll < wRare) return Create(RandomBase(ilvl, rng), ilvl, ItemRarity.Rare, rng);

        // unique: pick eligible unique
        var cands = new List<UniqueDef>();
        var ws = new List<float>();
        foreach (var u in DataRegistry.Uniques)
        {
            if (!DataRegistry.ClassAllows(u, classId)) continue;
            var b = DataRegistry.Bases[u.Base];
            if (b.ReqLevel <= ilvl && u.ReqLevel <= ilvl + 1)
            {
                cands.Add(u);
                ws.Add(u.Weight <= 0f ? 1f : u.Weight);
            }
        }
        if (cands.Count > 0)
            return MakeUnique(cands[rng.Weighted(ws)], rng);
        return Create(RandomBase(ilvl, rng), ilvl, ItemRarity.Rare, rng);
    }

    /// <summary>Creates a magic or rare charm (护符) for boss/trial rewards.</summary>
    public static ItemInstance RandomCharm(int ilvl, Rng rng, bool rare = false)
    {
        ItemRarity rarity = rare || rng.Chance(0.35f) ? ItemRarity.Rare : ItemRarity.Magic;
        return Create("charm_bone", Math.Max(1, ilvl), rarity, rng);
    }

    public static string RandomBase(int ilvl, Rng rng)
    {
        var cands = new List<ItemBaseDef>();
        var ws = new List<float>();
        foreach (var b in DataRegistry.BaseList)
        {
            if (b.ReqLevel > ilvl) continue;
            if (b.Slot == "charm") continue; // charms come from bosses/trials, not random base rolls
            float w = b.Tier switch
            {
                1 => 1.0f,
                2 => ilvl >= b.ReqLevel + 1 ? 1.0f : 0.25f,
                _ => ilvl >= b.ReqLevel + 1 ? 0.85f : 0.1f,
            };
            cands.Add(b);
            ws.Add(w);
        }
        if (cands.Count == 0) return "sword_short";
        return cands[rng.Weighted(ws)].Id;
    }

    // ------------------------------------------------------------ stat text

    public static readonly Dictionary<string, string> StatNames = new()
    {
        ["strength"] = "力量", ["dexterity"] = "敏捷", ["vitality"] = "体能", ["energy"] = "精力",
        ["maxHp"] = "生命上限", ["maxMp"] = "法力上限",
        ["maxHpPct"] = "生命上限", ["maxMpPct"] = "法力上限",
        ["damageFlat"] = "伤害", ["damagePct"] = "伤害加成", ["damageMore"] = "独立增伤", ["spellPower"] = "法术强度",
        ["attackSpeed"] = "攻击速度", ["critChance"] = "暴击几率", ["critDamage"] = "暴击伤害",
        ["deadlyStrike"] = "致命打击", ["crushingBlow"] = "压碎打击", ["penetration"] = "抗性穿透",
        ["attackRating"] = "攻击准确", ["physicalRes"] = "物理抗性", ["resMagic"] = "魔法抗性",
        ["lifeLeech"] = "生命偷取", ["manaLeech"] = "法力偷取",
        ["resFire"] = "火焰抗性", ["resCold"] = "冰霜抗性", ["resLightning"] = "闪电抗性", ["resPoison"] = "毒素抗性",
        ["armor"] = "防御", ["defensePct"] = "防御", ["moveSpeed"] = "移动速度", ["moveSpeedPct"] = "移动速度", ["magicFind"] = "寻宝",
        ["goldFind"] = "金币寻找", ["potionFindPct"] = "药水寻找", ["lifeOnKill"] = "击杀回复",
        ["hpRegen"] = "生命回复", ["mpRegen"] = "法力回复", ["mpRegenPct"] = "法力回复",
        ["manaCostPct"] = "法力消耗", ["projectileSlowPct"] = "减速投射物",
        ["fireDmgPct"] = "火焰伤害", ["coldDmgPct"] = "冰霜伤害", ["lightningDmgPct"] = "闪电伤害", ["poisonDmgPct"] = "毒素伤害",
        ["pierceChance"] = "穿刺几率", ["dodgeChance"] = "闪避", ["avoidChance"] = "躲避", ["evadeChance"] = "回避",
        ["stunChance"] = "眩晕几率", ["manaAbsorbPct"] = "法力护盾", ["resAll"] = "全抗",
    };

    private static readonly HashSet<string> PctStats = new() { "damagePct", "damageMore", "attackSpeed", "critChance", "critDamage", "deadlyStrike", "crushingBlow", "penetration", "physicalRes", "resMagic", "lifeLeech", "manaLeech", "resFire", "resCold", "resLightning", "resPoison", "moveSpeed", "moveSpeedPct", "magicFind", "goldFind", "maxHpPct", "maxMpPct", "mpRegenPct", "defensePct", "manaCostPct", "projectileSlowPct", "potionFindPct",
        "fireDmgPct", "coldDmgPct", "lightningDmgPct", "poisonDmgPct", "pierceChance", "dodgeChance", "avoidChance", "evadeChance", "stunChance", "manaAbsorbPct", "resAll" };

    public static string FormatMod(string stat, float value)
    {
        string name = StatNames.TryGetValue(stat, out string n) ? n : stat;
        string sign = value >= 0 ? "+" : "-";
        float abs = MathF.Abs(value);
        string val = MathF.Abs(abs - MathF.Round(abs)) < 0.001f ? ((int)MathF.Round(abs)).ToString() : abs.ToString("0.0");
        if (stat == "hpRegen" || stat == "mpRegen") return $"每秒{sign}{val} {name}";
        if (PctStats.Contains(stat)) return $"{sign}{val}% {name}";
        return $"{sign}{val} {name}";
    }

    // ------------------------------------------------------------ forge enhancement

    /// <summary>Adds the per-level forge enhancement bonus into a mods dictionary.</summary>
    public static void AddUpgradeMods(ItemInstance item, Dictionary<string, float> mods)
    {
        if (item == null || mods == null || item.Upgrade <= 0) return;
        int lv = Math.Clamp(item.Upgrade, 0, ItemInstance.MaxUpgrade);
        void Add(string k, float v) => mods[k] = (mods.TryGetValue(k, out float cur) ? cur : 0f) + v;
        if (item.Base.IsWeapon)
        {
            Add("damageFlat", 2f * lv);
            Add("spellPower", 1f * lv);
        }
        else
        {
            Add("armor", 6f * lv);
            Add("maxHp", 8f * lv);
            if (item.Slot == "amulet" || item.Slot == "ring") Add("spellPower", 1f * lv);
        }
    }

    public static Dictionary<string, float> UpgradeBonus(ItemInstance item)
    {
        var d = new Dictionary<string, float>();
        AddUpgradeMods(item, d);
        return d;
    }

    /// <summary>Item mods merged with its forge enhancement bonus (for tooltips & previews).</summary>
    public static Dictionary<string, float> CombinedMods(ItemInstance item)
    {
        var d = new Dictionary<string, float>();
        if (item?.Mods != null)
            foreach (var kv in item.Mods) d[kv.Key] = kv.Value;
        AddUpgradeMods(item, d);
        return d;
    }

    /// <summary>Per-level enhancement cost for the next level.</summary>
    public static (int gold, int embers) EnhanceCost(ItemInstance item)
    {
        if (item == null) return (0, 0);
        int next = Math.Min(ItemInstance.MaxUpgrade, item.Upgrade + 1);
        float rarityMul = item.RarityEnum switch
        {
            ItemRarity.Unique => 2.2f,
            ItemRarity.Rare => 1.6f,
            ItemRarity.Magic => 1.25f,
            _ => 1f,
        };
        int ilvl = Math.Max(1, item.Ilvl);
        int gold = Mathf.RoundToInt((40 + next * 30 + ilvl * 6) * rarityMul);
        int embers = Mathf.RoundToInt((6 + next * 5 + ilvl * 0.8f) * rarityMul);
        return (gold, embers);
    }

    public static string CannotEnhance(ItemInstance item, SaveData data)
    {
        if (item == null) return "请先选择一件物品";
        if (data == null) return "无存档数据";
        if (item.Upgrade >= ItemInstance.MaxUpgrade) return "已达最高强化等级 (+5)";
        var (gold, embers) = EnhanceCost(item);
        if (data.Gold < gold) return $"金币不足（需要 {gold}）";
        if (data.Embers < embers) return $"灰烬不足（需要 {embers}）";
        return null;
    }

    public static List<KeyValuePair<string, float>> OrderedMods(Dictionary<string, float> mods)
    {
        var order = new List<string> { "damageFlat", "damagePct", "damageMore", "spellPower", "attackSpeed", "critChance", "critDamage", "deadlyStrike", "crushingBlow", "penetration", "attackRating", "pierceChance", "lifeLeech", "manaLeech", "strength", "dexterity", "vitality", "energy", "maxHp", "maxMp", "maxHpPct", "maxMpPct", "armor", "defensePct", "physicalRes", "resFire", "resCold", "resLightning", "resPoison", "resMagic", "resAll", "moveSpeed", "moveSpeedPct", "hpRegen", "mpRegen", "mpRegenPct", "magicFind", "goldFind", "potionFindPct", "lifeOnKill", "manaCostPct", "projectileSlowPct", "fireDmgPct", "coldDmgPct", "lightningDmgPct", "poisonDmgPct", "dodgeChance", "avoidChance", "evadeChance", "stunChance", "manaAbsorbPct" };
        var list = new List<KeyValuePair<string, float>>();
        foreach (var key in order)
            if (mods.TryGetValue(key, out float v) && MathF.Abs(v) > 0.0001f) list.Add(new KeyValuePair<string, float>(key, v));
        return list;
    }
}
