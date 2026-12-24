using System;
using System.Collections.Generic;
using System.Linq;

namespace AshenDepths;

public class PlayerStats
{
    public float Strength, Dexterity, Vitality, Energy;
    public float MaxHp, MaxMp;
    public float DamageFlat, DamagePct, SpellPower;
    public float AttackSpeed, CritChance, CritDamage;
    public float LifeLeech, ManaLeech;
    public float ResFire, ResCold, ResLightning, ResPoison;
    public float Armor, MoveSpeed, MagicFind, HpRegen, MpRegen;
    public float WeaponMin, WeaponMax, WeaponAps;
    public string WeaponName = "徒手";
    public string WeaponType = "";
}

public class SaveData
{
    public const int InventorySize = 40;

    public int Version = 1;
    public int Level = 1;
    public int Xp = 0;
    public int StatPoints = 0;
    public int SkillPoints = 0;
    public int Strength = 10, Dexterity = 10, Vitality = 10, Energy = 10;
    public Dictionary<string, int> Skills = new();
    public List<ItemInstance> Inventory = new();
    public Dictionary<string, ItemInstance> Equipment = new();
    public int Gold = 0;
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

    public IEnumerable<ItemInstance> EquippedItems()
    {
        foreach (var kv in Equipment)
            if (kv.Value != null) yield return kv.Value;
    }

    public PlayerStats ComputeStats()
    {
        var s = new PlayerStats();
        var mods = new Dictionary<string, float>();
        foreach (var it in EquippedItems())
            foreach (var kv in it.Mods)
                mods[kv.Key] = (mods.TryGetValue(kv.Key, out float v) ? v : 0f) + kv.Value;
        float M(string k) => mods.TryGetValue(k, out float v) ? v : 0f;

        s.Strength = Strength + M("strength");
        s.Dexterity = Dexterity + M("dexterity");
        s.Vitality = Vitality + M("vitality");
        s.Energy = Energy + M("energy");
        s.MaxHp = 60 + Level * 8 + s.Vitality * 4 + M("maxHp");
        s.MaxMp = 30 + Level * 2 + s.Energy * 3 + M("maxMp");
        s.DamageFlat = M("damageFlat");
        s.DamagePct = M("damagePct");
        s.SpellPower = M("spellPower");
        s.AttackSpeed = M("attackSpeed");
        s.CritChance = Math.Clamp(5f + s.Dexterity * 0.15f + M("critChance"), 0f, 75f);
        s.CritDamage = 150f + M("critDamage");
        s.LifeLeech = M("lifeLeech");
        s.ManaLeech = M("manaLeech");
        s.ResFire = Math.Clamp(M("resFire"), -100f, 75f);
        s.ResCold = Math.Clamp(M("resCold"), -100f, 75f);
        s.ResLightning = Math.Clamp(M("resLightning"), -100f, 75f);
        s.ResPoison = Math.Clamp(M("resPoison"), -100f, 75f);
        s.Armor = M("armor");
        s.MoveSpeed = 100f + M("moveSpeed");
        s.MagicFind = M("magicFind");
        s.HpRegen = 0.5f + M("hpRegen");
        s.MpRegen = 1.0f + M("mpRegen");

        if (Equipment.TryGetValue("weapon", out var w) && w != null)
        {
            s.WeaponType = w.Base.WeaponType ?? "";
            // implicit weapon-type traits (shown in the item tooltip)
            switch (s.WeaponType)
            {
                case "sword": s.CritDamage += 10f; break;
                case "dagger": s.CritChance = Math.Clamp(s.CritChance + 5f, 0f, 75f); s.AttackSpeed += 10f; break;
                case "axe": s.DamagePct += 8f; break;
                case "mace": s.DamageFlat += 2f; s.CritDamage += 10f; break;
                case "wand": s.SpellPower += 6f; s.MpRegen += 0.5f; break;
            }
            s.WeaponMin = w.Base.DmgMin + s.DamageFlat;
            s.WeaponMax = w.Base.DmgMax + s.DamageFlat;
            s.WeaponAps = w.Base.Aps;
            s.WeaponName = w.DisplayName;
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
