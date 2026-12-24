using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

public enum DamageType { Physical = 0, Fire = 1, Cold = 2, Lightning = 3, Poison = 4 }

public class DamageInfo
{
    public float Amount;
    public DamageType Type = DamageType.Physical;
    public bool IsCrit;
    public bool IsSkill;
}

public static class Combat
{
    public static DamageType ParseType(string s) => s switch
    {
        "fire" => DamageType.Fire,
        "cold" => DamageType.Cold,
        "lightning" => DamageType.Lightning,
        "poison" => DamageType.Poison,
        _ => DamageType.Physical,
    };

    public static Color TypeColor(DamageType t) => t switch
    {
        DamageType.Fire => new Color("#ff9a3c"),
        DamageType.Cold => new Color("#7ad7ff"),
        DamageType.Lightning => new Color("#ffe066"),
        DamageType.Poison => new Color("#9ae05a"),
        _ => new Color("#f0ece0"),
    };

    public static string TypeName(DamageType t) => t switch
    {
        DamageType.Fire => "火焰",
        DamageType.Cold => "冰霜",
        DamageType.Lightning => "闪电",
        DamageType.Poison => "毒素",
        _ => "物理",
    };

    /// <summary>Apply armor / resistance mitigation. resist array is indexed by DamageType.</summary>
    public static float Mitigate(float amount, DamageType type, float armor, float[] resist, int attackerLevel)
    {
        float mult;
        if (type == DamageType.Physical)
        {
            float red = armor / (armor + 60f + 12f * attackerLevel);
            red = Math.Clamp(red, 0f, 0.75f);
            mult = 1f - red;
            // monsters.json defines physical resistance for golem / warden;
            // apply it multiplicatively alongside armor so that data takes effect.
            float physRes = resist != null && resist.Length > (int)DamageType.Physical
                ? resist[(int)DamageType.Physical] : 0f;
            mult *= 1f - Math.Clamp(physRes, -100f, 75f) / 100f;
        }
        else
        {
            float res = resist != null && (int)type < resist.Length ? resist[(int)type] : 0f;
            res = Math.Clamp(res, -100f, 75f);
            mult = 1f - res / 100f;
        }
        return MathF.Max(1f, MathF.Round(amount * mult));
    }
}
