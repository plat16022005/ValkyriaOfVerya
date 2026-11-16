using System.Collections;
using UnityEngine;

/// <summary>
/// [View / Combat] Lắng nghe sự kiện mất máu / hồi máu từ <see cref="HeroCombatController"/> 
/// và kích hoạt hiển thị số sát thương lơ lửng (Floating Damage Text) tại vị trí nhân vật.
/// <para>
/// Gắn script này lên Prefab của nhân vật (Hitomi, Ayu, Mika, Quái...).
/// Script sẽ tự động đọc tọa độ từ <see cref="CharacterSockets.ChestPosition"/> để số bay lên đẹp mắt từ ngực/đầu nhân vật.
/// </para>
/// </summary>
[RequireComponent(typeof(HeroCombatController))]
public class HeroDamageTextView : MonoBehaviour
{
    [Header("── Cấu Hình Bật / Tắt ────────────────────────────")]
    [Tooltip("Bật hiển thị số sát thương khi nhận đòn")]
    [SerializeField] private bool enableDamageText = true;

    [Tooltip("Bật hiển thị số hồi máu khi được buff")]
    [SerializeField] private bool enableHealText = true;

    [Header("── Độ Cao Hiển Thị (Offset) ─────────────────────────")]
    [Tooltip("Độ cao cộng thêm so với vị trí ngực (mét) để số xuất hiện thanh thoát quanh ngực/đầu")]
    [SerializeField] private float heightOffset = 0.45f;

    [Header("── Giãn Cách Hiệu Ứng Đầu Lượt ─────────────────────")]
    [Tooltip("Khoảng cách thời gian giữa các hiệu ứng đầu lượt (HoT, DoT...) để text không nổi cùng lúc (giây)")]
    [SerializeField] private float effectGapSeconds = 0.8f;

    private HeroCombatController combatController;
    private CharacterSockets sockets;

    private void Awake()
    {
        combatController = GetComponent<HeroCombatController>();
        sockets = GetComponent<CharacterSockets>();
    }

    private void OnEnable()
    {
        if (combatController != null)
        {
            combatController.OnTakeHit += HandleTakeHit;
            combatController.OnHealed += HandleHealed;
        }
    }

    private void OnDisable()
    {
        if (combatController != null)
        {
            combatController.OnTakeHit -= HandleTakeHit;
            combatController.OnHealed -= HandleHealed;
        }
    }

    /// <summary>
    /// Xử lý khi nhân vật bị tấn công: hiển thị số sát thương, né đòn (MISS) hoặc đỡ đòn (PARRY).
    /// </summary>
    private void HandleTakeHit(DamageResult damage, HeroCombatController attacker)
    {
        if (!enableDamageText) return;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;

        // 1. Trường hợp Né Đòn (Dodge / Miss)
        if (damage.IsMiss)
        {
            EffectPresentationQueue.RunStaggered(this, combatController, EffectKind.Damage, effectGapSeconds, () =>
                DamageTextManager.Instance.ShowCustom(GetSpawnPosition(), "MISS", DamageTextType.Miss));
            return;
        }

        if (damage.FinalDamage <= 0) return;

        // 2. Trường hợp Đỡ Đòn (Parry)
        if (damage.IsParry)
        {
            EffectPresentationQueue.RunStaggered(this, combatController, EffectKind.Damage, effectGapSeconds, () =>
                DamageTextManager.Instance.ShowCustom(GetSpawnPosition(), damage.FinalDamage.ToString(), DamageTextType.Parry));
            return;
        }

        // 3. Trường hợp Đòn Phản Kích (Counter-Attack)
        if (damage.IsCounter)
        {
            EffectPresentationQueue.RunStaggered(this, combatController, EffectKind.Damage, effectGapSeconds, () =>
                DamageTextManager.Instance.ShowCustom(GetSpawnPosition(), damage.FinalDamage.ToString(), DamageTextType.Counter));
            return;
        }

        // 4. Trường hợp Sát Thương Thường / Chí Mạng
        EffectPresentationQueue.RunStaggered(this, combatController, EffectKind.Damage, effectGapSeconds, () =>
            DamageTextManager.Instance.ShowDamage(GetSpawnPosition(), damage));
    }

    /// <summary>
    /// Xử lý khi nhân vật được cấp máu hồi phục.
    /// Luôn hiển thị trọn vẹn số máu được cấp (healAmount), kể cả khi mục tiêu đã đầy máu hoặc hồi dư.
    /// </summary>
    private void HandleHealed(int healAmount, HeroCombatController healer)
    {
        if (!enableHealText || healAmount <= 0) return;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;

        EffectPresentationQueue.RunStaggered(this, combatController, EffectKind.Heal, effectGapSeconds, () =>
            DamageTextManager.Instance.ShowHeal(GetSpawnPosition(), healAmount));
    }

    private IEnumerator DelayedShow(float delay, System.Action show)
    {
        yield return new WaitForSeconds(delay);
        show?.Invoke();
    }

    /// <summary>
    /// Tính toán tọa độ xuất hiện của số trên cơ thể nhân vật.
    /// </summary>
    private Vector3 GetSpawnPosition()
    {
        Vector3 basePos = sockets != null ? sockets.ChestPosition : (transform.position + Vector3.up * 1.1f);
        return basePos + (Vector3.up * heightOffset);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CÔNG CỤ TEST NHANH TRÊN TỪNG NHÂN VẬT
    // ─────────────────────────────────────────────────────────────────────────
    [ContextMenu("⚡ Test Bị Đánh Thường (850)")]
    private void TestTakeHitNormal()
    {
        DamageResult dmg = new DamageResult(850, 850, 0, false);
        HandleTakeHit(dmg, null);
    }

    [ContextMenu("💥 Test Bị Đánh Chí Mạng (2,450)")]
    private void TestTakeHitCrit()
    {
        DamageResult dmg = new DamageResult(2450, 2450, 0, true);
        HandleTakeHit(dmg, null);
    }

    [ContextMenu("💚 Test Được Hồi Máu (+900)")]
    private void TestReceiveHeal()
    {
        HandleHealed(900, null);
    }
}
