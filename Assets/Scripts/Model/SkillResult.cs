using System;
using System.Collections.Generic;

/// <summary>
/// [Model] Kết quả chi tiết sau khi thực thi một kỹ năng (Skill) của Tướng.
/// </summary>
[Serializable]
public struct SkillResult
{
    public bool IsSuccess;
    public string Message;
    public SkillType SkillType;
    public HeroCombatController Caster;
    public List<TargetDameInfo> TargetDamages;
    public List<TargetHealInfo> TargetHeals;
    public float HealAmount;

    public static SkillResult Create(HeroCombatController caster, SkillType skillType)
    {
        return new SkillResult
        {
            IsSuccess = true,
            Message = string.Empty,
            SkillType = skillType,
            Caster = caster,
            TargetDamages = new List<TargetDameInfo>(),
            TargetHeals = new List<TargetHealInfo>(),
            HealAmount = 0f
        };
    }

    public static SkillResult Failed(string reason)
    {
        return new SkillResult
        {
            IsSuccess = false,
            Message = reason,
            TargetDamages = new List<TargetDameInfo>(),
            TargetHeals = new List<TargetHealInfo>(),
            HealAmount = 0f
        };
    }

    public void AddDamageInfo(HeroCombatController target, DamageResult damage)
    {
        if (TargetDamages == null) TargetDamages = new List<TargetDameInfo>();

        var existing = TargetDamages.Find(d => d.Target == target);
        if (existing != null)
        {
            existing.Damages.Add(damage);
        }
        else
        {
            var info = new TargetDameInfo { Target = target };
            info.Damages.Add(damage);
            TargetDamages.Add(info);
        }
    }

    public void AddHealInfo(HeroCombatController target, float actualHealed, float requestedHeal)
    {
        if (TargetHeals == null) TargetHeals = new List<TargetHealInfo>();
        TargetHeals.Add(new TargetHealInfo
        {
            Target = target,
            ActualHealed = actualHealed,
            RequestedHeal = requestedHeal
        });
    }
}

[Serializable]
public class TargetDameInfo
{
    public HeroCombatController Target;
    public List<DamageResult> Damages = new();

    public int TotalDamage
    {
        get
        {
            int sum = 0;
            if (Damages == null) return 0;
            foreach (var hit in Damages)
            {
                sum += hit.FinalDamage;
            }
            return sum;
        }
    }
}

[Serializable]
public class TargetHealInfo
{
    public HeroCombatController Target;
    public float ActualHealed;
    public float RequestedHeal;
}

public enum SkillType
{
    NormalAttack,
    ActiveSkill,
    Ultimate,
    Passive
}