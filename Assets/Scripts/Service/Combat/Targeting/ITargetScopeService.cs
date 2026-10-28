using System.Collections.Generic;

/// <summary>
/// [Interface] Dịch vụ xử lý, định tuyến và phân giải mục tiêu trong trận đấu dựa trên TargetScope.
/// </summary>
public interface ITargetScopeService
{
    /// <summary>
    /// Lấy danh sách tất cả các mục tiêu bị ảnh hưởng bởi chiêu thức khi nhắm vào mainTarget.
    /// </summary>
    List<HeroCombatController> GetAffectedTargets(
        TargetScope scope,
        HeroCombatController caster,
        HeroCombatController mainTarget,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies
    );

    /// <summary>
    /// Lấy danh sách tất cả mục tiêu hợp lệ mà người chơi CÓ THỂ CLICK CHỌN (Selectable Targets).
    /// Tuân thủ nguyên tắc chọn theo từng hàng từ gần ra xa, trừ khi là chiêu thức đặc biệt hoặc được phép chọn tự do.
    /// </summary>
    List<HeroCombatController> GetSelectableTargets(
        TargetScope scope,
        HeroCombatController caster,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies,
        bool allowFreeTargeting = false
    );

    /// <summary>
    /// Tự động tìm kiếm mục tiêu mặc định tối ưu nhất (Dành cho Auto-Battle / AI ra chiêu).
    /// </summary>
    HeroCombatController GetDefaultTarget(
        TargetScope scope,
        HeroCombatController caster,
        List<HeroCombatController> allAllies,
        List<HeroCombatController> allEnemies
    );

    /// <summary>Kiểm tra xem TargetScope này là chiêu Tấn công (nhắm vào kẻ địch) hay không.</summary>
    bool IsOffensive(TargetScope scope);

    /// <summary>Kiểm tra xem TargetScope này là chiêu Hỗ trợ / Hồi máu (nhắm vào đồng đội hoặc bản thân) hay không.</summary>
    bool IsSupport(TargetScope scope);
}
