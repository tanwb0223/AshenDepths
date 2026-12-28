using System;
using System.Collections.Generic;
using System.Linq;

namespace AshenDepths;

public class PlayerStats
{
    public float Strength, Dexterity, Vitality, Energy;
    public float MaxHp, MaxMp;
    public float DamageFlat, DamagePct, DamageMore, SpellPower;
    public float AttackSpeed, CritChance, CritDamage, DeadlyStrike;
    public float LifeLeech, ManaLeech;
    public float ResFire, ResCold, ResLightning, ResPoison, ResMagic, PhysicalRes;
    /// <summary>防御值（暗黑2 的 Defense）：只用于闪避（命中判定），不做减伤。</summary>
    public float Armor;
    /// <summary>攻击准确率（暗黑2 的 Attack Rating）：与目标防御决定命中率。</summary>
    public float AttackRating;
    /// <summary>格挡几率：来自副手盾牌的格挡基础值 + 敏捷修正（上限 75%）。</summary>
    public float BlockChance;
    /// <summary>抗性穿透（破免时仅 1/5 生效）。</summary>
    public float Penetration;
    /// <summary>压碎打击几率（暗黑2 Crushing Blow）。</summary>
    public float CrushingBlow;
    public float MoveSpeed, MagicFind, HpRegen, MpRegen;
    // ---- class / skill-tree derived stats ----
    public float FireDmgPct, ColdDmgPct, LightningDmgPct, PoisonDmgPct;
    public float GoldFind, PotionFindPct, LifeOnKill;
    public float StunChance, PierceChance;
    public float DodgeChance, AvoidChance, EvadeChance;
    public float ManaCostPct, ManaAbsorbPct, ProjectileSlowPct;
    /// <summary>Compiled special effects from equipped uniques, set bonuses and socketed items.</summary>
    public List<SpecialEffectDef> Specials = new();
    public float WeaponMin, WeaponMax, WeaponAps;
    public string WeaponName = "徒手";
    public string WeaponType = "";
}

public class QuestState
{
    /// <summary>active | done ("ready" is derived in Story).</summary>
    public string State = "active";
    public Dictionary<string, int> Progress = new();
}

public class SaveData
{
    public const int InventoryPageSize = 40;
    public const int InventoryPages = 3;
    public const int InventorySize = InventoryPageSize * InventoryPages;
    /// <summary>Maximum stacked health potions.</summary>
    public const int MaxPotions = 99;

    public int Version = 8;
    public string ClassId = "warrior";
    public string Difficulty = "normal";
    public List<string> UnlockedDifficulties = new() { "normal" };
    public List<string> Achievements = new();
    public Dictionary<string, int> AchievementProgress = new();
    // ---- codex (图鉴) ----
    public List<string> SeenMonsters = new();
    public List<string> SeenBases = new();
    public List<string> SeenUniques = new();
    public List<string> SeenSkills = new();
    public List<string> SeenGems = new();
    public List<string> SeenRunewords = new();
    // ---- drop statistics (掉落百科) ----
    public Dictionary<string, int> DropCounts = new();
    public Dictionary<string, int> DropFirstDepth = new();
    public Dictionary<string, int> RarityCounts = new();
    public int Level = 1;
    public int Xp = 0;
    public int StatPoints = 0;
    public int SkillPoints = 0;
    public int Strength = 10, Dexterity = 10, Vitality = 10, Energy = 10;
    public Dictionary<string, int> Skills = new();
    public Dictionary<string, int> Gems = new();
    public List<ItemInstance> Inventory = new();
    public Dictionary<string, ItemInstance> Equipment = new();
    public int Gold = 0;
    public int Embers = 0;
    public int Potions = 3;
    public int Depth = 1;
    /// <summary>Deepest region reached in this run (used for endless milestones and records).</summary>
    public int MaxDepth = 1;
    /// <summary>Seed of the single persistent open world (formerly the per-floor seed).</summary>
    public int FloorSeed = 0;
    // ---- v8 open world state ----
    /// <summary>Player position inside the continuous world; &lt;=0 places the player at the region entrance.</summary>
    public float WorldX = 0f;
    public float WorldY = 0f;
    /// <summary>Per-region consumed state (dead spawns, chests, shrines, campfires, bosses).</summary>
    public Dictionary<int, WorldRegionSave> RegionStates = new();
    /// <summary>Persisted vitals; &lt;= 0 means "unspecified" (spawn at full).</summary>
    public float Hp = -1f;
    public float Mp = -1f;
    public int Kills = 0;
    public float PlayTime = 0;
    public bool DefeatedWarden = false;

    // ---- v5 story system ----
    public int Chapter = 1;
    public List<string> StoryFlags = new();
    public Dictionary<string, QuestState> Quests = new();
    public Dictionary<string, int> NpcTalks = new();
    public bool EndingSeen = false;
    public bool UnlockedEndless = false;
    // ---- Boss Rush records ----
    public int RushBestWave = 0;
    public float RushBestTime = 0f;
    // ---- relics (run-scoped) & collection ----
    public List<string> Relics = new();
    public List<string> SeenRelics = new();
    // ---- appearance (幻化) ----
    /// <summary>Selected cloak/aura colour theme id (empty = default class colour).</summary>
    public string Appearance = "";
    /// <summary>Unlocked appearance theme ids (unlocked via achievements / codex).</summary>
    public List<string> UnlockedAppearances = new();
    // ---- prestige (转生) ----
    /// <summary>Number of prestige resets completed (0 = never).</summary>
    public int Prestige = 0;
    /// <summary>Permanent paragon points earned per prestige (each grants +2% damage, +2% life, +2% magic find).</summary>
    public int ParagonPoints = 0;
    /// <summary>Lifetime deepest floor across all runs (used for prestige rewards).</summary>
    public int LifetimeMaxDepth = 1;
    // ---- endless milestones (v7) ----
    /// <summary>Milestone tiers already granted in this run, so rebuilding a floor never re-awards them.</summary>
    public List<int> EndlessMilestones = new();

    public static readonly string[] EquipSlots = { "weapon", "offhand", "helm", "armor", "gloves", "boots", "belt", "amulet", "ring1", "ring2", "charm" };

    public static readonly Dictionary<string, string> SlotNames = new()
    {
        ["weapon"] = "武器", ["offhand"] = "副手", ["helm"] = "头盔", ["armor"] = "护甲",
        ["gloves"] = "手套", ["boots"] = "靴子", ["belt"] = "腰带", ["amulet"] = "护符",
        ["ring1"] = "戒指", ["ring2"] = "戒指", ["charm"] = "护符",
    };

    public static SaveData CreateNew(string classId = "warrior")
    {
        var cls = DataRegistry.ClassFor(classId);
        var d = new SaveData { ClassId = cls?.Id ?? "warrior", Difficulty = "normal" };
        d.UnlockedDifficulties = new List<string> { "normal" };
        if (cls != null)
        {
            d.Strength = cls.BaseStr;
            d.Dexterity = cls.BaseDex;
            d.Vitality = cls.BaseVit;
            d.Energy = cls.BaseEnergy;
            if (!string.IsNullOrEmpty(cls.StarterSkill) && DataRegistry.SkillMap.ContainsKey(cls.StarterSkill))
                d.Skills[cls.StarterSkill] = 1;
        }
        var rng = new Rng(12345);
        string weaponBase = d.ClassId switch
        {
            "mage" => "apprentice_wand",
            "hunter" => "short_bow",
            _ => "sword_short",
        };
        if (DataRegistry.Bases.ContainsKey(weaponBase))
            d.Equipment["weapon"] = ItemGenerator.Create(weaponBase, 1, ItemRarity.Normal, rng);
        else
            d.Equipment["weapon"] = ItemGenerator.Create("sword_short", 1, ItemRarity.Normal, rng);
        d.Equipment["armor"] = ItemGenerator.Create("armor_leather", 1, ItemRarity.Normal, rng);
        return d;
    }

    public static int XpToNext(int level) => (int)(40.0 * Math.Pow(level, 1.45));

    /// <summary>Prestige (转生) is unlocked after clearing the story or reaching depth 20 in any run.</summary>
    public bool CanPrestige => (EndingSeen || UnlockedEndless || Chapter >= 6 || MaxDepth >= 20) && Level >= 20;
    public static int PrestigeParagonGain(int level, int maxDepth, int prestige)
        => Math.Max(1, (int)Math.Floor(level / 10.0) + (int)Math.Floor(Math.Max(0, maxDepth - 15) / 5.0) + 1);

    public int SkillLevel(string id) => Skills.TryGetValue(id, out int lv) ? lv : 0;

    /// <summary>Gold cost to reset attribute or skill points (scales with level).</summary>
    public static int RespecCost(int level) => 80 + Math.Max(1, level) * 12;

    /// <summary>Number of attribute points that would be refunded by a reset (relative to class base attributes).</summary>
    public int AllocatedStatPoints()
    {
        var cls = DataRegistry.ClassFor(ClassId);
        int bs = cls != null ? cls.BaseStr : 10, bd = cls != null ? cls.BaseDex : 10;
        int bv = cls != null ? cls.BaseVit : 10, be = cls != null ? cls.BaseEnergy : 10;
        return Math.Max(0, Strength - bs) + Math.Max(0, Dexterity - bd) + Math.Max(0, Vitality - bv) + Math.Max(0, Energy - be);
    }

    /// <summary>Refunds all allocated attribute points and restores the class base attributes.</summary>
    public int ResetAttributes()
    {
        var cls = DataRegistry.ClassFor(ClassId);
        int refund = AllocatedStatPoints();
        Strength = cls != null ? cls.BaseStr : 10;
        Dexterity = cls != null ? cls.BaseDex : 10;
        Vitality = cls != null ? cls.BaseVit : 10;
        Energy = cls != null ? cls.BaseEnergy : 10;
        StatPoints += refund;
        return refund;
    }

    /// <summary>Points refunded by a skill reset: every invested rank, except the free class starter rank 1.</summary>
    public int RefundableSkillPoints()
    {
        var cls = DataRegistry.ClassFor(ClassId);
        string starter = cls?.StarterSkill;
        int total = 0;
        foreach (var def in DataRegistry.ClassSkills(ClassId))
        {
            int lv = SkillLevel(def.Id);
            if (lv <= 0) continue;
            total += def.Id == starter ? Math.Max(0, lv - 1) : lv;
        }
        return total;
    }

    /// <summary>Refunds all invested skill points (keeps only the class starter skill at rank 1).</summary>
    public int ResetSkills()
    {
        var cls = DataRegistry.ClassFor(ClassId);
        string starter = cls?.StarterSkill;
        int refund = 0;
        foreach (var def in DataRegistry.ClassSkills(ClassId))
        {
            int lv = SkillLevel(def.Id);
            if (lv <= 0) continue;
            if (def.Id == starter)
            {
                refund += lv - 1;
                Skills[def.Id] = 1;
            }
            else
            {
                refund += lv;
                Skills.Remove(def.Id);
            }
        }
        SkillPoints += refund;
        return refund;
    }

    public IEnumerable<ItemInstance> EquippedItems()
    {
        foreach (var kv in Equipment)
            if (kv.Value != null) yield return kv.Value;
    }

    public PlayerStats ComputeStats() => ComputeStats(null, null);

    /// <summary>Simulates equipping <paramref name="overrideItem"/> in <paramref name="overrideSlot"/> and computes the resulting stats.</summary>
    public PlayerStats ComputeStats(ItemInstance overrideItem, string overrideSlot)
    {
        var cls = DataRegistry.ClassFor(ClassId);
        var s = new PlayerStats();

        // ---- effective equipment view (override supported for item comparison) ----
        var eqView = new Dictionary<string, ItemInstance>(Equipment);
        if (overrideItem != null && !string.IsNullOrEmpty(overrideSlot)) eqView[overrideSlot] = overrideItem;

        var mods = new Dictionary<string, float>();
        void MergeMods(Dictionary<string, float> src)
        {
            if (src == null) return;
            foreach (var kv in src)
                mods[kv.Key] = (mods.TryGetValue(kv.Key, out float v) ? v : 0f) + kv.Value;
        }
        // equipment mods + socketed gem/rune mods
        foreach (var it in eqView.Values)
        {
            if (it == null) continue;
            MergeMods(it.Mods);
            ItemGenerator.AddUpgradeMods(it, mods);
            if (it.Socketed != null)
                foreach (var gid in it.Socketed)
                {
                    var gem = DataRegistry.Gem(gid);
                    if (gem != null) MergeMods(gem.Mods);
                }
            // active runeword adds its own bonus mods (in addition to socketed rune mods)
            var rw = it.Runeword;
            if (rw != null) MergeMods(rw.Mods);
        }
        // unique specials + D2-style set bonuses (2/3 piece tiers)
        var setCounts = new Dictionary<string, int>();
        foreach (var it in eqView.Values)
        {
            if (it == null) continue;
            if (it.Specials != null) s.Specials.AddRange(it.Specials);
            string setId = it.SetId;
            if (!string.IsNullOrEmpty(setId))
                setCounts[setId] = setCounts.TryGetValue(setId, out int c) ? c + 1 : 1;
        }
        foreach (var kv in setCounts)
        {
            var setDef = DataRegistry.SetFor(kv.Key);
            if (setDef?.Bonuses == null) continue;
            foreach (var bonus in setDef.Bonuses)
            {
                if (bonus == null || kv.Value < bonus.Pieces) continue;
                MergeMods(bonus.Mods);
                if (bonus.Specials != null) s.Specials.AddRange(bonus.Specials);
            }
        }
        // prestige paragon bonuses (permanent, applied on top of everything)
        if (ParagonPoints > 0)
        {
            mods["damagePct"] = (mods.TryGetValue("damagePct", out float ppD) ? ppD : 0f) + ParagonPoints * 2f;
            mods["maxHpPct"] = (mods.TryGetValue("maxHpPct", out float ppH) ? ppH : 0f) + ParagonPoints * 2f;
            mods["magicFind"] = (mods.TryGetValue("magicFind", out float ppM) ? ppM : 0f) + ParagonPoints * 2f;
        }
        // relics currently held in this run
        if (Relics != null)
            foreach (var rid in Relics)
            {
                var rd = DataRegistry.Relic(rid);
                if (rd?.Mods != null) MergeMods(rd.Mods);
            }
        float M(string k) => mods.TryGetValue(k, out float v) ? v : 0f;
        void AddMod(string k, float v)
        {
            if (MathF.Abs(v) < 1e-6f) return;
            mods[k] = M(k) + v;
        }
        void AddPassive(Dictionary<string, float> passive, float factor)
        {
            if (passive == null) return;
            foreach (var kv in passive) AddMod(kv.Key, kv.Value * factor);
        }

        ItemInstance weapon = Equipment.TryGetValue("weapon", out var wCur) ? wCur : null;
        if (overrideItem != null && overrideSlot == "weapon") weapon = overrideItem;
        string weaponType = weapon != null ? (weapon.Base.WeaponType ?? "") : "";

        // ---- passive skills, weapon masteries and the single active aura ----
        SkillDef bestAura = null;
        int bestAuraRank = 0;
        foreach (var def in DataRegistry.ClassSkills(ClassId))
        {
            int rank = SkillLevel(def.Id);
            if (rank <= 0) continue;
            if (def.Kind == "passive")
            {
                AddPassive(def.Passive, rank);
                if (!string.IsNullOrEmpty(weaponType) && def.PassiveWeapon != null
                    && def.PassiveWeapon.TryGetValue(weaponType, out var wm))
                    AddPassive(wm, rank);
            }
            else if (def.Kind == "aura")
            {
                // only one aura is active: highest rank wins, ties go to the higher req-level aura
                if (bestAura == null || rank > bestAuraRank
                    || (rank == bestAuraRank && def.ReqLevel >= bestAura.ReqLevel))
                {
                    bestAura = def;
                    bestAuraRank = rank;
                }
            }
        }
        if (bestAura != null)
        {
            float auraMult = 1f + DataRegistry.SynergyPercent(bestAura, this) / 100f;
            AddPassive(bestAura.Passive, bestAuraRank * auraMult);
        }

        // ---- attributes ----
        s.Strength = Strength + M("strength");
        s.Dexterity = Dexterity + M("dexterity");
        s.Vitality = Vitality + M("vitality");
        s.Energy = Energy + M("energy");

        // ---- resource pools (class growth + vitality/energy + % bonuses) ----
        int hpPerLevel = cls != null ? cls.HpPerLevel : 8;
        int mpPerLevel = cls != null ? cls.MpPerLevel : 2;
        float maxHpPct = M("maxHpPct");
        float maxMpPct = M("maxMpPct");
        s.MaxHp = (50f + Level * hpPerLevel + s.Vitality * 4f + M("maxHp")) * (1f + maxHpPct / 100f);
        s.MaxMp = (28f + Level * mpPerLevel + s.Energy * 3f + M("maxMp")) * (1f + maxMpPct / 100f);

        s.DamageFlat = M("damageFlat");
        s.DamagePct = M("damagePct");
        s.DamageMore = M("damageMore");
        s.SpellPower = M("spellPower");
        s.AttackSpeed = M("attackSpeed");
        s.CritChance = Math.Clamp(5f + s.Dexterity * 0.15f + M("critChance"), 0f, 75f);
        s.CritDamage = 150f + M("critDamage");
        s.DeadlyStrike = Math.Clamp(M("deadlyStrike"), 0f, 100f);
        s.LifeLeech = M("lifeLeech");
        s.ManaLeech = M("manaLeech");

        float resAll = M("resAll");
        s.ResFire = Math.Clamp(M("resFire") + resAll, -100f, 75f);
        s.ResCold = Math.Clamp(M("resCold") + resAll, -100f, 75f);
        s.ResLightning = Math.Clamp(M("resLightning") + resAll, -100f, 75f);
        s.ResPoison = Math.Clamp(M("resPoison") + resAll, -100f, 75f);
        s.ResMagic = Math.Clamp(M("resMagic") + resAll, -100f, 75f);
        // D2 player physical DR cap 50%
        s.PhysicalRes = Math.Clamp(M("physicalRes"), -100f, 50f);

        s.Armor = M("armor") * (1f + M("defensePct") / 100f);
        // D2 attack rating: 20 + dex*5 + bonuses
        s.AttackRating = MathF.Max(1f, 20f + s.Dexterity * 5f + M("attackRating"));
        s.Penetration = Math.Clamp(M("penetration"), 0f, 100f);
        s.CrushingBlow = Math.Clamp(M("crushingBlow"), 0f, 100f);
        s.StunChance = Math.Clamp(M("stunChance"), 0f, 60f);
        s.PierceChance = Math.Clamp(M("pierceChance"), 0f, 100f);
        s.DodgeChance = Math.Clamp(M("dodgeChance"), 0f, 40f);
        s.AvoidChance = Math.Clamp(M("avoidChance"), 0f, 40f);
        s.EvadeChance = Math.Clamp(M("evadeChance"), 0f, 40f);
        s.ManaCostPct = Math.Clamp(M("manaCostPct"), -75f, 50f);
        s.ManaAbsorbPct = Math.Clamp(M("manaAbsorbPct"), 0f, 60f);
        s.ProjectileSlowPct = Math.Clamp(M("projectileSlowPct"), 0f, 70f);
        s.GoldFind = Math.Clamp(M("goldFind"), 0f, 200f);
        s.PotionFindPct = Math.Clamp(M("potionFindPct"), 0f, 50f);
        s.LifeOnKill = Math.Max(0f, M("lifeOnKill"));
        s.FireDmgPct = Math.Max(0f, M("fireDmgPct"));
        s.ColdDmgPct = Math.Max(0f, M("coldDmgPct"));
        s.LightningDmgPct = Math.Max(0f, M("lightningDmgPct"));
        s.PoisonDmgPct = Math.Max(0f, M("poisonDmgPct"));
        s.MoveSpeed = (100f + M("moveSpeed")) * (1f + M("moveSpeedPct") / 100f);
        s.MagicFind = M("magicFind");
        s.HpRegen = 0.5f + M("hpRegen");
        s.MpRegen = (1.0f + M("mpRegen")) * (1f + M("mpRegenPct") / 100f);
        // block: shield base + dex modifier (simplified D2 block formula), cap 75%
        // uses the effective equipment view so an offhand override (item comparison) is reflected
        float shieldBlock = 0f;
        if (eqView.TryGetValue("offhand", out var off) && off != null) shieldBlock = off.Base.Block;
        s.BlockChance = shieldBlock > 0f ? Math.Clamp(shieldBlock + (s.Dexterity - 10f) * 0.5f, 5f, 75f) : 0f;

        if (weapon != null)
        {
            s.WeaponType = weaponType;
            // implicit weapon-type traits (shown in the item tooltip)
            switch (s.WeaponType)
            {
                case "sword": s.CritDamage += 10f; break;
                case "dagger": s.CritChance = Math.Clamp(s.CritChance + 5f, 0f, 75f); s.AttackSpeed += 10f; break;
                case "axe": s.DamagePct += 8f; break;
                case "mace": s.DamageFlat += 2f; s.CritDamage += 10f; break;
                case "wand": s.SpellPower += 6f; s.MpRegen += 0.5f; break;
            }
            s.WeaponMin = weapon.Base.DmgMin + s.DamageFlat;
            s.WeaponMax = weapon.Base.DmgMax + s.DamageFlat;
            s.WeaponAps = weapon.Base.Aps;
            s.WeaponName = weapon.DisplayName;
        }
        else
        {
            s.WeaponMin = 2 + s.DamageFlat;
            s.WeaponMax = 4 + s.DamageFlat;
            s.WeaponAps = 1.5f;
            s.WeaponName = "徒手";
        }
        return s;
    }

    public bool CanEquip(ItemInstance item)
    {
        if (item == null || item.ReqLevel > Level) return false;
        string req = item.ClassReq;
        if (!string.IsNullOrEmpty(req) && req != ClassId) return false;
        return true;
    }

    /// <summary>Returns the reason an item cannot be equipped, or null when it can.</summary>
    public string EquipBlockReason(ItemInstance item)
    {
        if (item == null) return null;
        if (item.ReqLevel > Level) return $"需要等级 {item.ReqLevel}";
        string req = item.ClassReq;
        if (!string.IsNullOrEmpty(req) && req != ClassId)
            return $"职业限定：{DataRegistry.ClassFor(req)?.Name ?? req}";
        return null;
    }

    /// <summary>Number of equipped pieces belonging to the given set.</summary>
    public int EquippedSetPieces(string setId)
    {
        if (string.IsNullOrEmpty(setId)) return 0;
        int n = 0;
        foreach (var it in EquippedItems())
            if (it != null && it.SetId == setId) n++;
        return n;
    }

    /// <summary>The equipment slot that this item would occupy / replace if equipped.</summary>
    public string SlotForComparison(ItemInstance item)
    {
        if (item == null) return null;
        if (item.Slot == "ring")
        {
            if (!Equipment.TryGetValue("ring1", out var r1) || r1 == null) return "ring1";
            if (!Equipment.TryGetValue("ring2", out var r2) || r2 == null) return "ring2";
            return "ring1";
        }
        return item.Slot;
    }

    /// <summary>Computes the stats the player would have if equipped with <paramref name="item"/>.</summary>
    public PlayerStats ComputeStatsWith(ItemInstance item) => item == null ? ComputeStats() : ComputeStats(item, SlotForComparison(item));

    public static string TargetSlotFor(SaveData d, ItemInstance item)
    {
        if (item.Slot == "ring")
            return !d.Equipment.ContainsKey("ring1") || d.Equipment["ring1"] == null ? "ring1" : "ring2";
        return item.Slot;
    }

    /// <summary>Equip an item from inventory. Returns false if not allowed / no space.</summary>
    public bool EquipFromInventory(ItemInstance item)
    {
        if (item == null || !Inventory.Contains(item)) return false;
        if (!CanEquip(item)) return false;
        string slot = TargetSlotFor(this, item);
        if (item.Slot == "ring" && Equipment.TryGetValue("ring1", out var r1) && r1 != null && Equipment.TryGetValue("ring2", out var r2) && r2 != null)
        {
            // both rings occupied -> swap with ring1
            slot = "ring1";
        }
        Inventory.Remove(item);
        if (Equipment.TryGetValue(slot, out var old) && old != null)
        {
            if (Inventory.Count >= InventorySize)
            {
                Inventory.Add(item);
                return false;
            }
            Inventory.Add(old);
        }
        Equipment[slot] = item;
        return true;
    }

    public ItemInstance Unequip(string slot)
    {
        if (!Equipment.TryGetValue(slot, out var item) || item == null) return null;
        if (Inventory.Count >= InventorySize) return null;
        Equipment.Remove(slot);
        Inventory.Add(item);
        return item;
    }
}
