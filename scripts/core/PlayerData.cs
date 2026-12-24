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
    public float WeaponMin, WeaponMax, WeaponAps;
    public string WeaponName = "徒手";
    public string WeaponType = "";
}

public class SaveData
{
    public const int InventorySize = 40;

    public int Version = 2;
    public int Level = 1;
    public int Xp = 0;
    public int StatPoints = 0;
    public int SkillPoints = 0;
    public int Strength = 10, Dexterity = 10, Vitality = 10, Energy = 10;
    public Dictionary<string, int> Skills = new();
    public List<ItemInstance> Inventory = new();
    public Dictionary<string, ItemInstance> Equipment = new();
    public int Gold = 0;
    public int Embers = 0;
    public int Potions = 3;
    public int Depth = 1;
    public int FloorSeed = 0;
    /// <summary>Persisted vitals; &lt;= 0 means "unspecified" (spawn at full).</summary>
    public float Hp = -1f;
    public float Mp = -1f;
    public int Kills = 0;
    public float PlayTime = 0;
    public bool DefeatedWarden = false;

    public static readonly string[] EquipSlots = { "weapon", "offhand", "helm", "armor", "gloves", "boots", "belt", "amulet", "ring1", "ring2" };

    public static readonly Dictionary<string, string> SlotNames = new()
    {
        ["weapon"] = "武器", ["offhand"] = "副手", ["helm"] = "头盔", ["armor"] = "护甲",
        ["gloves"] = "手套", ["boots"] = "靴子", ["belt"] = "腰带", ["amulet"] = "护符",
        ["ring1"] = "戒指", ["ring2"] = "戒指",
    };

    public static SaveData CreateNew()
    {
        var d = new SaveData();
        d.Skills["cleave"] = 1;
        d.Skills["fireball"] = 1;
        var rng = new Rng(12345);
        d.Equipment["weapon"] = ItemGenerator.Create("sword_short", 1, ItemRarity.Normal, rng);
        d.Equipment["armor"] = ItemGenerator.Create("armor_leather", 1, ItemRarity.Normal, rng);
        return d;
    }

    public static int XpToNext(int level) => (int)(40.0 * Math.Pow(level, 1.45));

    public int SkillLevel(string id) => Skills.TryGetValue(id, out int lv) ? lv : 0;

    /// <summary>Gold cost to reset attribute or skill points (scales with level).</summary>
    public static int RespecCost(int level) => 80 + Math.Max(1, level) * 12;

    /// <summary>Number of attribute points that would be refunded by a reset.</summary>
    public int AllocatedStatPoints()
        => Math.Max(0, Strength - 10) + Math.Max(0, Dexterity - 10) + Math.Max(0, Vitality - 10) + Math.Max(0, Energy - 10);

    /// <summary>Refunds all allocated attribute points and restores base attributes to 10.</summary>
    public int ResetAttributes()
    {
        int refund = AllocatedStatPoints();
        Strength = 10; Dexterity = 10; Vitality = 10; Energy = 10;
        StatPoints += refund;
        return refund;
    }

    /// <summary>Points that would be refunded by a skill reset: only ranks above the free unlock rank 1.</summary>
    public int RefundableSkillPoints()
    {
        int total = 0;
        foreach (var kv in Skills)
            if (kv.Value > 1 && DataRegistry.SkillMap.ContainsKey(kv.Key)) total += kv.Value - 1;
        return total;
    }

    /// <summary>Refunds invested skill ranks (keeps each unlocked skill at level 1).</summary>
    public int ResetSkills()
    {
        int refund = 0;
        var keys = new List<string>(Skills.Keys);
        foreach (var k in keys)
        {
            if (!DataRegistry.SkillMap.ContainsKey(k)) continue;
            int lv = Skills[k];
            if (lv > 1) { refund += lv - 1; Skills[k] = 1; }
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
        var s = new PlayerStats();
        var mods = new Dictionary<string, float>();
        foreach (var kv in Equipment)
        {
            var it = kv.Value;
            if (overrideItem != null && overrideSlot == kv.Key) it = overrideItem;
            if (it == null) continue;
            foreach (var m in it.Mods)
                mods[m.Key] = (mods.TryGetValue(m.Key, out float v) ? v : 0f) + m.Value;
        }
        if (overrideItem != null && !Equipment.ContainsKey(overrideSlot))
        {
            foreach (var m in overrideItem.Mods)
                mods[m.Key] = (mods.TryGetValue(m.Key, out float v) ? v : 0f) + m.Value;
        }
        ItemInstance weapon = Equipment.TryGetValue("weapon", out var wCur) ? wCur : null;
        if (overrideItem != null && overrideSlot == "weapon") weapon = overrideItem;
        float M(string k) => mods.TryGetValue(k, out float v) ? v : 0f;

        s.Strength = Strength + M("strength");
        s.Dexterity = Dexterity + M("dexterity");
        s.Vitality = Vitality + M("vitality");
        s.Energy = Energy + M("energy");
        s.MaxHp = 60 + Level * 8 + s.Vitality * 4 + M("maxHp");
        s.MaxMp = 30 + Level * 2 + s.Energy * 3 + M("maxMp");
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
        s.ResFire = Math.Clamp(M("resFire"), -100f, 75f);
        s.ResCold = Math.Clamp(M("resCold"), -100f, 75f);
        s.ResLightning = Math.Clamp(M("resLightning"), -100f, 75f);
        s.ResPoison = Math.Clamp(M("resPoison"), -100f, 75f);
        s.ResMagic = Math.Clamp(M("resMagic"), -100f, 75f);
        // 暗黑2 玩家物理抗性（伤害减免 DR%）上限 50%
        s.PhysicalRes = Math.Clamp(M("physicalRes"), -100f, 50f);
        s.Armor = M("armor");
        // 暗黑2 攻击准确率：基础 20 + 敏捷*5 + 装备加成
        s.AttackRating = MathF.Max(1f, 20f + s.Dexterity * 5f + M("attackRating"));
        s.Penetration = Math.Clamp(M("penetration"), 0f, 100f);
        s.CrushingBlow = Math.Clamp(M("crushingBlow"), 0f, 100f);
        s.MoveSpeed = 100f + M("moveSpeed");
        s.MagicFind = M("magicFind");
        s.HpRegen = 0.5f + M("hpRegen");
        s.MpRegen = 1.0f + M("mpRegen");
        // 格挡：盾牌基础格挡 + 敏捷修正（简化暗黑2 格挡公式），上限 75%
        float shieldBlock = 0f;
        if (Equipment.TryGetValue("offhand", out var off) && off != null) shieldBlock = off.Base.Block;
        s.BlockChance = shieldBlock > 0f ? Math.Clamp(shieldBlock + (s.Dexterity - 10f) * 0.5f, 5f, 75f) : 0f;

        if (weapon != null)
        {
            s.WeaponType = weapon.Base.WeaponType ?? "";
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

    public bool CanEquip(ItemInstance item) => item.ReqLevel <= Level;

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
