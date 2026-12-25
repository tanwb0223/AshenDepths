using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>伤害类型，顺序与 resist 数组下标一致（暗黑2 六系：物理 / 火 / 冰 / 电 / 毒 / 魔法）。</summary>
public enum DamageType { Physical = 0, Fire = 1, Cold = 2, Lightning = 3, Poison = 4, Magic = 5 }

public class DamageInfo
{
    public float Amount;
    public DamageType Type = DamageType.Physical;
    public bool IsCrit;
    public bool IsSkill;
    /// <summary>是否进行攻击准确率（命中）判定：普攻与物理近战技能命中判定，法术自动命中。</summary>
    public bool UsesAr;
    /// <summary>抗性穿透百分比（暗黑2 中破免时对免疫怪物仅按 1/5 生效）。</summary>
    public float Penetration;
    /// <summary>压碎打击几率（0-100）。</summary>
    public float CrushingChance;
}

// =====================================================================
// 伤害计算公式（充分参考暗黑破坏神2）
// =====================================================================
// 一次物理/元素命中按以下顺序结算：
//
// 1) 命中判定（暗黑2 Chance to Hit）：
//       hit% = clamp( 2 * AR/(AR+Def) * alvl/(alvl+dlvl), 5%, 95% )
//    AR   = 20 + 敏捷*5 + 装备攻击准确率
//    Def  = 装备防御值（原 armor 词缀，防御只影响闪避，不做减伤）
//    法术（火球、霜影步）不进行命中判定，自动命中。
//
// 2) 基础伤害：
//    普攻：武器伤害 roll(WeaponMin, WeaponMax)
//    物理技能：技能基础 + 每级成长 + 武器伤害*武器系数
//    法术技能：技能基础 + 每级成长 + 法术强度
//
// 3) 属性加成（与暗黑2 武器类型加成一致，按武器类型选主属性）：
//    剑/斧/锤/巨剑：1 + 力量*1%
//    匕首：          1 + 敏捷*1.2%
//    法杖：          1 + 精力*1%
//    法术：          1 + 精力*1.2%
//
// 4) 增伤乘区（暗黑2 的 ED% 与独立乘区）：
//    × (1 + 伤害加成% / 100)      ← 相当于 Enhanced Damage，同一乘区相加
//    × (1 + 独立增伤% / 100)      ← 相当于 More 独立乘区，逐条相乘
//
// 5) 暴击（暗黑2 重击/致命打击）：
//    暴击率 = clamp(暴击几率 + 致命打击%, 0 ~ 75%)
//    暴击伤害倍数 = 暴击伤害% / 100（默认 150%）
//
// 6) 目标减伤（按伤害类型分别结算，各系抗性独立）：
//    物理：× (1 - 物理抗性% / 100)，玩家物理抗性上限 50%，怪物上限 95%
//    元素/魔法：× (1 - 有效抗性% / 100)，玩家抗性范围 -100% ~ 75%
//    抗性穿透：先按穿透值降低目标抗性；若目标原本免疫（抗性 ≥ 100%），
//              则按暗黑2 规则穿透仅以 1/5 效果破免，仍 ≥100% 则完全免疫（伤害 0）
//    最终伤害 = max(1, round(伤害 × 减伤系数))；免疫时返回 0
//
// 7) 压碎打击（暗黑2 Crushing Blow）：
//    物理命中时按几率触发，额外削减目标当前生命的 25%（精英/Boss 12.5%），
//    该额外伤害再受目标物理抗性影响。
//
// 8) 持续伤害（灼烧 / 中毒）：
//    火系命中附加灼烧 = 最终伤害 × 12% /秒，持续 3 秒（每 0.5 秒结算一次）
//    毒系命中附加中毒 = 最终伤害 × 10% /秒，持续 4 秒（每 0.6 秒结算一次）
//    命中玩家时灼烧/中毒比例降低为 7% / 8%
// =====================================================================

public static class Combat
{
    public const int TypeCount = 6;

    public static DamageType ParseType(string s) => s switch
    {
        "fire" => DamageType.Fire,
        "cold" => DamageType.Cold,
        "lightning" => DamageType.Lightning,
        "poison" => DamageType.Poison,
        "magic" => DamageType.Magic,
        _ => DamageType.Physical,
    };

    public static string ResistKey(DamageType t) => t switch
    {
        DamageType.Fire => "fire",
        DamageType.Cold => "cold",
        DamageType.Lightning => "lightning",
        DamageType.Poison => "poison",
        DamageType.Magic => "magic",
        _ => "physical",
    };

    public static Color TypeColor(DamageType t) => t switch
    {
        DamageType.Fire => new Color("#ff9a3c"),
        DamageType.Cold => new Color("#7ad7ff"),
        DamageType.Lightning => new Color("#ffe066"),
        DamageType.Poison => new Color("#9ae05a"),
        DamageType.Magic => new Color("#c58cff"),
        _ => new Color("#f0ece0"),
    };

    public static string TypeName(DamageType t) => t switch
    {
        DamageType.Fire => "火焰",
        DamageType.Cold => "冰霜",
        DamageType.Lightning => "闪电",
        DamageType.Poison => "毒素",
        DamageType.Magic => "魔法",
        _ => "物理",
    };

    /// <summary>Expanding AoE burst sheet (6 frames, 48x48 cells) matching the damage type.</summary>
    public static string NovaFx(DamageType t) => t switch
    {
        DamageType.Cold => "fx/frost_nova.png",
        DamageType.Lightning => "fx/lightning.png",
        DamageType.Poison => "fx/poison_cloud.png",
        DamageType.Magic => "fx/arcane_nova.png",
        DamageType.Physical => "fx/shockwave.png",
        _ => "fx/explosion.png", // Fire
    };

    /// <summary>Projectile sheet (2 frames, 16x16 cells) for non-weapon elemental shots.</summary>
    public static string ShotFx(DamageType t) => t switch
    {
        DamageType.Fire => "fx/fireball.png",
        DamageType.Cold => "fx/ice_shard.png",
        DamageType.Lightning => "fx/spark_orb.png",
        DamageType.Poison => "fx/toxic_orb.png",
        DamageType.Magic => "fx/arcane_orb.png",
        _ => "fx/bolt.png",
    };

    /// <summary>暗黑2 命中率公式：2*AR/(AR+Def) * alvl/(alvl+dlvl)，限制在 5%~95%。</summary>
    public static float HitChance(float attackRating, float defense, int attackerLevel, int defenderLevel)
    {
        float ar = MathF.Max(1f, attackRating);
        float def = MathF.Max(0f, defense);
        float ratio = 2f * ar / (ar + def);
        int al = Math.Max(1, attackerLevel), dl = Math.Max(1, defenderLevel);
        float lvl = al / (float)(al + dl);
        return Math.Clamp(ratio * lvl, 0.05f, 0.95f);
    }

    /// <summary>按暗黑2 规则计算最终伤害：目标各系抗性独立、物理抗性有上限、免疫与 1/5 破免。</summary>
    public static float MitigateDamage(float amount, DamageType type, float[] resist, float penetration = 0f, bool playerTarget = false)
    {
        int idx = (int)type;
        float res = resist != null && idx < resist.Length ? resist[idx] : 0f;
        float pen = MathF.Max(0f, penetration);

        if (!playerTarget && res >= 100f)
        {
            // 免疫：穿透只有 1/5 效果（暗黑2 破免规则）
            res = 100f - pen * 0.2f;
            if (res >= 100f) return 0f;
        }
        else
        {
            res -= pen;
        }

        // 玩家抗性上限：物理 50%，其余 75%；怪物上限 95%
        float lo = -100f;
        float hi;
        if (playerTarget) hi = type == DamageType.Physical ? 50f : 75f;
        else hi = 95f;
        res = Math.Clamp(res, lo, hi);

        float mult = 1f - res / 100f;
        if (mult <= 0f) return 0f;
        return MathF.Max(1f, MathF.Round(amount * mult));
    }

    /// <summary>兼容旧签名：内部按暗黑2 规则转交 MitigateDamage 处理。</summary>
    public static float Mitigate(float amount, DamageType type, float armor, float[] resist, int attackerLevel)
        => MitigateDamage(amount, type, resist, 0f, false);

    public static float CritChancePercent(float critChance, float deadlyStrike) => Math.Clamp(critChance + deadlyStrike, 0f, 75f);

    public static float CritMultiplier(float critDamagePercent) => MathF.Max(1f, critDamagePercent / 100f);
}
