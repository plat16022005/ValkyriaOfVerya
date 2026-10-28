using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Abstract Service] Lớp nền tảng trừu tượng cho mọi Service Kỹ năng của Tướng.
/// Quản lý tham chiếu (Owner, Config, SkillPointService, TargetScopeService) và các phương thức tiện ích dùng chung.
/// </summary>
public abstract class BaseHeroSkillService : ISkillService
{
    public HeroCombatController Owner { get; protected set; }
    public HeroSkillConfig Config { get; protected set; }
    protected ISkillPointService SkillPointService { get; set; }
    protected ITargetScopeService TargetScopeService { get; set; } = global::TargetScopeService.Instance;

    public virtual void Initialize(HeroCombatController owner, HeroSkillConfig config, ISkillPointService skillPointService)
    {
        Owner = owner;
        Config = config;
        SkillPointService = skillPointService;
        TargetScopeService = global::TargetScopeService.Instance;
    }

    public virtual bool CanCastActiveSkill()
    {
        if (Owner == null || Owner.IsDead) return false;
        if (Owner.EffectService != null && !Owner.EffectService.CanAct()) return false;
        int cost = Config != null && Config.ActiveSkill != null ? Mathf.Abs(Config.ActiveSkill.skillPointDelta) : 1;
        if (cost <= 0) cost = 1;
        return SkillPointService != null && SkillPointService.CanConsume(cost);
    }

    public virtual bool CanCastUltimate()
    {
        if (Owner == null || Owner.IsDead || Owner.RuntimeStats == null) return false;
        if (Owner.EffectService != null && !Owner.EffectService.CanAct()) return false;
        float cost = Config != null && Config.UltimateSkill != null && Config.UltimateSkill.rageCost > 0f 
            ? Config.UltimateSkill.rageCost 
            : 100f;
        return RageService.CanUnleashUltimate(Owner.RuntimeStats.CurrentRage, cost);
    }

    // ── CÁC PHƯƠNG THỨC TRỪU TƯỢNG ĐỂ CLASS TƯỚNG TỰ TRIỂN KHAI LOGIC RIÊNG ───
    public abstract SkillResult ExecuteNormalAttack(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    );

    public abstract SkillResult ExecuteActiveSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    );

    public abstract SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    );

    public virtual void OnCombatStart(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    ) { }

    public virtual void ApplyPassiveSkill(
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null
    ) { }

    public virtual void ModifyOutgoingDamage(ref DamageResult damage, HeroCombatController target) { }

    public virtual void OnTurnStart() { }

    public virtual void OnTurnEnd() { }

    // ── HELPER TIỆN ÍCH QUẢN LÝ NỘ KHÍ ───────────────────────────────────────
    protected void AddRage(float amount)
    {
        if (Owner == null || Owner.IsDead || Owner.RuntimeStats == null || amount <= 0f) return;

        float oldRage = Owner.RuntimeStats.CurrentRage;
        float newRage = Mathf.Clamp(oldRage + amount, 0f, Owner.RuntimeStats.MaxRage);
        Owner.RuntimeStats.SetRage(newRage);

        Owner.NotifyRageChanged();
    }

    protected void ConsumeRage(float amount = 100f)
    {
        if (Owner == null || Owner.RuntimeStats == null) return;

        float newRage = RageService.ConsumeRageForUltimate(Owner.RuntimeStats.CurrentRage, amount);
        Owner.RuntimeStats.SetRage(newRage);

        Owner.NotifyRageChanged();
    }

    // ── HELPER THỰC THI SÁT THƯƠNG / HỒI MÁU THEO HIT FRAME ─────────────────
    protected void ExecuteSkillHits(
        List<SkillHitEntry> hits, 
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies, 
        List<HeroCombatController> allEnemies, 
        SkillResult result,
        SkillType skillType = SkillType.NormalAttack,
        string skillName = "",
        SkillConfigEntry skillConfig = null)
    {
        if (Owner != null)
        {
            Owner.QueueSkillHits(hits, mainTarget, allAllies, allEnemies, result, skillType, skillName, skillConfig);
        }
    }
}
