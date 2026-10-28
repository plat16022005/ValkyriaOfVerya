using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Service] Triển khai kỹ năng mặc định cho các Hero.
/// Tự động đọc và thực thi toàn bộ thông số từ HeroSkillConfig (SP, Nộ, từng Thức Đánh TargetScope và Sát thương/Hồi máu).
/// </summary>
public class DefaultHeroSkillService : BaseHeroSkillService
{
    // ── 1. ĐÁNH THƯỜNG MẶC ĐỊNH ───────────────────────────────────────────────
    public override SkillResult ExecuteNormalAttack(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (Owner == null || Owner.IsDead) return SkillResult.Failed("Hero đã chết, không thể ra đòn!");
        if (mainTarget == null || mainTarget.IsDead) return SkillResult.Failed("Mục tiêu không hợp lệ!");

        SkillConfigEntry normalConfig = Config != null ? Config.NormalAttack : null;
        int spDelta = normalConfig != null && normalConfig.skillPointDelta != 0 ? normalConfig.skillPointDelta : 1;

        // 1. Hồi SP
        if (spDelta > 0)
        {
            SkillPointService?.AddPoints(spDelta);
        }

        SkillResult result = SkillResult.Create(Owner, SkillType.NormalAttack, mainTarget, normalConfig);

        // 2. Thực thi các thức đánh / hồi máu / buff theo Hit Frame
        List<SkillHitEntry> hits = normalConfig != null && normalConfig.hits != null && normalConfig.hits.Count > 0
            ? normalConfig.hits
            : new List<SkillHitEntry> { new SkillHitEntry("Đòn Đơn", TargetScope.SingleEnemy, 1.0f) };

        ExecuteSkillHits(hits, mainTarget, allAllies, allEnemies, result, SkillType.NormalAttack, normalConfig?.skillName ?? "Đánh Thường", normalConfig);

        return result;
    }

    // ── 2. ACTIVE SKILL MẶC ĐỊNH ──────────────────────────────────────────────
    public override SkillResult ExecuteActiveSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (Owner == null || Owner.IsDead) return SkillResult.Failed("Hero đã chết, không thể ra đòn!");

        SkillConfigEntry activeConfig = Config != null ? Config.ActiveSkill : null;
        int spCost = activeConfig != null ? Mathf.Abs(activeConfig.skillPointDelta) : 1;
        if (spCost <= 0) spCost = 1;

        // 1. Tiêu hao SP
        if (SkillPointService != null && !SkillPointService.TryConsume(spCost))
        {
            return SkillResult.Failed("Không đủ Điểm Kỹ Năng (SP) chung!");
        }

        SkillResult result = SkillResult.Create(Owner, SkillType.ActiveSkill, mainTarget, activeConfig);

        // 2. Thực thi đòn đánh / hồi máu / buff theo Animation Hit Frame
        List<SkillHitEntry> hits = activeConfig != null && activeConfig.hits != null && activeConfig.hits.Count > 0
            ? activeConfig.hits
            : new List<SkillHitEntry> 
            { 
                new SkillHitEntry(
                    activeConfig != null && activeConfig.IsHealSkill ? "Hồi Máu" : "Chiến Kỹ", 
                    activeConfig != null && activeConfig.IsHealSkill ? TargetScope.LowestHpAlly : TargetScope.SingleEnemy, 
                    activeConfig != null && activeConfig.IsHealSkill ? 0f : 1.6f) 
            };

        ExecuteSkillHits(hits, mainTarget, allAllies, allEnemies, result, SkillType.ActiveSkill, activeConfig?.skillName ?? "Chiến Kỹ", activeConfig);

        return result;
    }

    // ── 3. TUYỆT KỸ MẶC ĐỊNH ──────────────────────────────────────────────────
    public override SkillResult ExecuteUltimateSkill(
        HeroCombatController mainTarget, 
        List<HeroCombatController> allAllies = null, 
        List<HeroCombatController> allEnemies = null)
    {
        if (!CanCastUltimate()) return SkillResult.Failed("Chưa đủ Nộ Khí để tung Tuyệt Kỹ!");

        SkillConfigEntry ultConfig = Config != null ? Config.UltimateSkill : null;
        float rageCost = ultConfig != null && ultConfig.rageCost > 0f ? ultConfig.rageCost : 100f;

        // 1. Tiêu hao Nộ
        ConsumeRage(rageCost);

        SkillResult result = SkillResult.Create(Owner, SkillType.Ultimate, mainTarget, ultConfig);

        // 2. Thực thi đòn đánh / hồi máu / buff theo Animation Hit Frame
        List<SkillHitEntry> hits = ultConfig != null && ultConfig.hits != null && ultConfig.hits.Count > 0
            ? ultConfig.hits
            : new List<SkillHitEntry> 
            { 
                new SkillHitEntry(
                    ultConfig != null && ultConfig.IsHealSkill ? "Đại Hồi Phục" : "Tuyệt Kỹ", 
                    ultConfig != null && ultConfig.IsHealSkill ? TargetScope.AllAllies : TargetScope.SingleEnemy, 
                    ultConfig != null && ultConfig.IsHealSkill ? 0f : 2.5f) 
            };

        ExecuteSkillHits(hits, mainTarget, allAllies, allEnemies, result, SkillType.Ultimate, ultConfig?.skillName ?? "Tuyệt Kỹ", ultConfig);

        return result;
    }
}
