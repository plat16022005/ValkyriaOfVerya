using System;
using System.Collections.Generic;

/// <summary>
/// [Service Interface] Định nghĩa các hợp đồng quản lý Hiệu Ứng Trạng Thái (Buff / Debuff / DoT) cho Tướng.
/// </summary>
public interface IStatusEffectService
{
    /// <summary>Danh sách các hiệu ứng đang có hiệu lực.</summary>
    IReadOnlyList<BaseStatusEffect> ActiveEffects { get; }

    /// <summary>Sự kiện khi một hiệu ứng mới được áp dụng: (Effect).</summary>
    event Action<BaseStatusEffect> OnEffectAdded;

    /// <summary>Sự kiện khi một hiệu ứng hết hạn hoặc bị xóa: (Effect).</summary>
    event Action<BaseStatusEffect> OnEffectRemoved;

    /// <summary>Sự kiện khi hiệu ứng kích hoạt sát thương/hồi phục theo lượt: (Effect, ActualValue).</summary>
    event Action<BaseStatusEffect, float> OnEffectTick;

    /// <summary>
    /// Gán một hiệu ứng mới lên Tướng sở hữu Service này.
    /// </summary>
    void ApplyEffect(BaseStatusEffect newEffect, HeroCombatController caster);

    /// <summary>
    /// Kiểm tra xem Tướng có hiệu ứng cụ thể theo ID hay không.
    /// </summary>
    bool HasEffect(string effectId);

    /// <summary>
    /// Lấy hiệu ứng theo ID.
    /// </summary>
    BaseStatusEffect GetEffect(string effectId);

    /// <summary>
    /// Kiểm tra xem Tướng có được phép hành động trong lượt này hay không (kiểm tra Stun, Freeze...).
    /// </summary>
    bool CanAct();

    /// <summary>
    /// Kích hoạt toàn bộ hiệu ứng ở ĐẦU LƯỢT (DoT Trừ máu, HoT Hồi phục).
    /// </summary>
    void TriggerTurnStart();

    /// <summary>
    /// Kích hoạt toàn bộ hiệu ứng ở CUỐI LƯỢT (Giảm số lượt hiệu lực và dọn dẹp effect hết hạn).
    /// </summary>
    void TriggerTurnEnd();

    /// <summary>
    /// Chuyển giao sát thương nhận vào qua các hiệu ứng phòng thủ (Khiên chắn, Giảm sát thương...).
    /// </summary>
    void ModifyIncomingDamage(ref DamageResult damage, HeroCombatController attacker);

    /// <summary>
    /// Xóa một hiệu ứng cụ thể theo ID.
    /// </summary>
    bool RemoveEffect(string effectId);

    /// <summary>
    /// Thanh tẩy toàn bộ các hiệu ứng bất lợi (Debuffs / DoT / CC).
    /// </summary>
    void CleanseDebuffs();

    /// <summary>
    /// Xóa toàn bộ hiệu ứng (khi Tướng tử trận hoặc kết thúc trận đấu).
    /// </summary>
    void ClearAllEffects();
}
