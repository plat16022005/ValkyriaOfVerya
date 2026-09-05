using System.Collections.Generic;

/// <summary>
/// [Static Facade Helper] Cung cấp lối truy cập tĩnh nhanh chóng vào TargetScopeService.
/// </summary>
public static class TargetHelper
{
    public static List<HeroCombatController> GetAffectedTargets(
        TargetScope scope,
        HeroCombatController caster,
        HeroCombatController mainTarget,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies)
    {
        return TargetScopeService.Instance.GetAffectedTargets(scope, caster, mainTarget, allAllies, allEnemies);
    }

    public static List<HeroCombatController> GetSelectableTargets(
        TargetScope scope,
        HeroCombatController caster,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies)
    {
        return TargetScopeService.Instance.GetSelectableTargets(scope, caster, allAllies, allEnemies);
    }

    public static HeroCombatController GetDefaultTarget(
        TargetScope scope,
        HeroCombatController caster,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies)
    {
        return TargetScopeService.Instance.GetDefaultTarget(scope, caster, allAllies, allEnemies);
    }
}
