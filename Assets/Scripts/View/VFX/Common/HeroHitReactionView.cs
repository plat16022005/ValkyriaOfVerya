using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX] Quản lý phản hồi trúng đòn chung cho TOÀN BỘ NHÂN VẬT (Universal Hit Feedback):
/// 1. Chớp sáng cơ thể (Hit Flash): Khởi đầu ở mức dịu 80% rồi mờ dần mượt mà về bình thường (Fade Out), không bị cháy sáng.
/// 2. Khựng hình vi mô (Hit Stop / Freeze): Đóng băng animation 0.06s tạo cảm giác lực cản cực mạnh chuẩn anime.
/// 3. Giật nảy vi mô (Micro Knockback Jolt) theo hướng bị tấn công.
/// 4. Sinh Particle tia lửa va chạm (Hit Spark) tại ngực (ChestSocket).
/// 5. Hỗ trợ Nguyên Tố Mở Rộng: Kẻ tấn công có thể đè (override) Particle nguyên tố (Lôi, Hỏa, Băng, Chém...) và màu chớp sáng.
/// 6. Xử lý Đòn Kết Liễu: Bắt cả OnTakeHit và OnDied để quái tử trận vẫn nổ hiệu ứng mãn nhãn.
/// </summary>
[RequireComponent(typeof(HeroCombatController))]
public class HeroHitReactionView : MonoBehaviour
{
    [Header("── 1. Chớp Sáng Cơ Thể (Hit Flash) ─────────────────")]
    [Tooltip("Bật hiệu ứng chớp sáng cơ thể khi bị đánh trúng")]
    [SerializeField] private bool enableHitFlash = true;

    [Tooltip("Màu chớp sáng mặc định (khởi đầu ở mức 80% dịu mắt, tránh chói lóa hay cháy sáng)")]
    [ColorUsage(true, true)]
    [SerializeField] private Color defaultFlashColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Tooltip("Thời gian mờ dần từ 80% về bình thường (giây, 0.08s - 0.12s cho độ mượt tự nhiên)")]
    [SerializeField] private float flashDuration = 0.2f;

    [Header("── 2. Khựng Hình Vi Mô (Hit Stop / Freeze) ──────────")]
    [Tooltip("Tạm dừng Animation trong tích tắc khi chạm đòn tạo cảm giác lực cản nặng nề như kiếm chém ngập thịt / sét giật co thắt")]
    [SerializeField] private bool enableHitStop = true;

    [Tooltip("Thời gian khựng hình đòn thường (giây, 0.05s - 0.07s là chuẩn anime)")]
    [SerializeField] private float hitStopDuration = 0.06f;

    [Tooltip("Thời gian khựng hình đòn chí mạng Crit (giây, khựng lâu hơn tạo độ đã tay)")]
    [SerializeField] private float hitStopCritDuration = 0.10f;

    [Header("── 3. Particle Trúng Đòn (Hit Spark) ───────────────")]
    [Tooltip("Prefab Particle va chạm mặc định (tia lửa văng ra khi không có nguyên tố đặc thù)")]
    [SerializeField] private GameObject defaultHitSparkPrefab;

    [Tooltip("Thời gian tự hủy của Particle va chạm (giây)")]
    [SerializeField] private float hitSparkLifetime = 0.6f;

    [Header("── 4. Giật Lùi Vi Mô (Micro Knockback Jolt) ─────────")]
    [Tooltip("Bật hiệu ứng giật lùi nhẹ khi trúng đòn tạo độ nặng cho đòn đánh")]
    [SerializeField] private bool enableMicroJolt = true;

    [Tooltip("Khoảng cách giật lùi về sau (mét)")]
    [SerializeField] private float joltDistance = 0.08f;

    [Tooltip("Thời gian giật lùi và hồi lại vị trí (giây)")]
    [SerializeField] private float joltDuration = 0.1f;

    private HeroCombatController combatController;
    private CharacterSockets sockets;
    private Animator animator;
    private Renderer[] characterRenderers;
    private MaterialPropertyBlock propBlock;
    private Coroutine activeFlashCoroutine;
    private Coroutine activeJoltCoroutine;
    private Coroutine activeHitStopCoroutine;
    private Vector3 originalLocalPosition;
    private bool hasOriginalPos;

    // Hỗ trợ cả URP Lit tiêu chuẩn lẫn UTS (Unity Toon Shader) mà các model anime sử dụng
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissiveColorId = Shader.PropertyToID("_Emissive_Color");
    private static readonly int EmissiveColorAltId = Shader.PropertyToID("_EmissiveColor");

    private void Awake()
    {
        combatController = GetComponent<HeroCombatController>();
        sockets = GetComponent<CharacterSockets>();
        animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
        characterRenderers = GetComponentsInChildren<Renderer>(true);
        propBlock = new MaterialPropertyBlock();
        originalLocalPosition = transform.localPosition;
        hasOriginalPos = true;
    }

    private void OnEnable()
    {
        if (combatController != null)
        {
            combatController.OnTakeHit += HandleTakeHit;
            combatController.OnDied += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (combatController != null)
        {
            combatController.OnTakeHit -= HandleTakeHit;
            combatController.OnDied -= HandleDied;
        }

        ResetFlash();

        if (activeHitStopCoroutine != null)
        {
            StopCoroutine(activeHitStopCoroutine);
            activeHitStopCoroutine = null;
        }

        if (animator != null)
        {
            animator.speed = 1f;
        }

        if (hasOriginalPos)
        {
            transform.localPosition = originalLocalPosition;
        }
    }

    /// <summary>
    /// Xử lý khi nhận đòn đánh thường xuyên từ kẻ địch.
    /// </summary>
    private void HandleTakeHit(DamageResult damage, HeroCombatController attacker)
    {
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;
        Vector3? attackerPos = attacker != null ? attacker.transform.position : (Vector3?)null;
        PlayHitFeedback(null, null, attackerPos, damage.IsCrit);
    }

    /// <summary>
    /// Xử lý đòn đánh kết liễu: Dù kẻ địch đã chết, vẫn kích hoạt phản hồi chớp sáng và nổ đòn đánh mãn nhãn.
    /// </summary>
    private void HandleDied(HeroCombatController deadHero)
    {
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.IsSkippingBattle) return;
        PlayHitFeedback(null, null, null, false);
    }

    /// <summary>
    /// Kích hoạt chuỗi phản hồi trúng đòn toàn diện:
    /// Cho phép kẻ tấn công (Attacker) hoặc kỹ năng truyền vào Particle nguyên tố riêng và màu chớp sáng tương ứng.
    /// </summary>
    /// <param name="customSparkPrefab">Prefab Particle riêng của chiêu thức (ví dụ: tia sét, quả cầu lửa, vết chém kiếm)</param>
    /// <param name="customFlashColor">Màu chớp sáng riêng (ví dụ: cam đỏ cho lửa, xanh tuyết cho băng, trắng tím cho sét)</param>
    /// <param name="attackerPosition">Vị trí kẻ tấn công để tính hướng giật lùi</param>
    /// <param name="isCrit">Đòn đánh có chí mạng hay không</param>
    public void PlayHitFeedback(
        GameObject customSparkPrefab = null, 
        Color? customFlashColor = null, 
        Vector3? attackerPosition = null, 
        bool isCrit = false)
    {
        // 1. Khựng hình vi mô (Hit Stop / Freeze)
        if (enableHitStop && animator != null)
        {
            float stopDuration = isCrit ? hitStopCritDuration : hitStopDuration;
            if (activeHitStopCoroutine != null) StopCoroutine(activeHitStopCoroutine);
            activeHitStopCoroutine = StartCoroutine(HitStopRoutine(stopDuration));
        }

        // 2. Sinh Particle trúng đòn (Ưu tiên hạt riêng của chiêu, nếu không có dùng hạt mặc định)
        GameObject sparkPrefab = customSparkPrefab != null ? customSparkPrefab : defaultHitSparkPrefab;
        SpawnHitSpark(sparkPrefab);

        // 3. Chớp sáng cơ thể: 80% rồi mờ dần mượt mà về bình thường
        if (enableHitFlash)
        {
            Color colorToUse = customFlashColor ?? defaultFlashColor;
            if (isCrit)
            {
                // Chí mạng thì sáng hơn một chút
                colorToUse *= 1.2f;
            }

            float duration = isCrit ? flashDuration * 1.25f : flashDuration;

            if (activeFlashCoroutine != null) StopCoroutine(activeFlashCoroutine);
            activeFlashCoroutine = StartCoroutine(HitFlashRoutine(colorToUse, duration));
        }

        // 4. Giật lùi vi mô (Micro Knockback Jolt)
        if (enableMicroJolt)
        {
            Vector3 pushDir = Vector3.back;
            if (attackerPosition.HasValue)
            {
                pushDir = (transform.position - attackerPosition.Value).normalized;
                pushDir.y = 0f;
            }

            float dist = isCrit ? joltDistance * 1.4f : joltDistance;

            if (activeJoltCoroutine != null) StopCoroutine(activeJoltCoroutine);
            activeJoltCoroutine = StartCoroutine(MicroJoltRoutine(pushDir, dist));
        }
    }

    /// <summary>
    /// Khựng hình Animation trong tích tắc (Hit Stop) tạo cảm giác lưỡi kiếm / tia sét va chạm cực nặng.
    /// </summary>
    private IEnumerator HitStopRoutine(float duration)
    {
        if (animator == null) yield break;

        float prevSpeed = animator.speed > 0f ? animator.speed : 1f;
        animator.speed = 0f;

        yield return new WaitForSeconds(duration);

        if (animator != null)
        {
            animator.speed = prevSpeed;
        }

        activeHitStopCoroutine = null;
    }

    /// <summary>
    /// Sinh Particle tại vị trí ngực (ChestSocket) của nhân vật.
    /// </summary>
    private void SpawnHitSpark(GameObject prefab)
    {
        if (prefab == null) return;

        Vector3 spawnPos = sockets != null ? sockets.ChestPosition : transform.position + Vector3.up * 1.0f;
        GameObject spark = Instantiate(prefab, spawnPos, Quaternion.identity);
        Destroy(spark, hitSparkLifetime);
    }

    /// <summary>
    /// Coroutine chớp sáng cơ thể: Đạt đỉnh ở mức ~80% rồi mờ dần mượt mà (Fade Out) về bình thường,
    /// tạo cảm giác va chạm êm dịu, không bị chói mắt hay giật nháy khó chịu.
    /// </summary>
    private IEnumerator HitFlashRoutine(Color peakColor, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            // Mờ dần tuyến tính từ peakColor (80%) về 0 (đen)
            float fade = 1f - t;
            Color currentColor = peakColor * fade;

            SetRenderersFlash(true, currentColor);
            elapsed += Time.deltaTime;
            yield return null;
        }

        SetRenderersFlash(false, Color.black);
        activeFlashCoroutine = null;
    }

    /// <summary>
    /// Áp dụng màu Emission lên toàn bộ Renderers thông qua MaterialPropertyBlock (0 sinh bản sao Material, 0 rác RAM).
    /// </summary>
    private void SetRenderersFlash(bool isFlashing, Color color)
    {
        if (characterRenderers == null || characterRenderers.Length == 0) return;

        for (int i = 0; i < characterRenderers.Length; i++)
        {
            Renderer r = characterRenderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(propBlock);

            if (isFlashing)
            {
                propBlock.SetColor(EmissionColorId, color);
                propBlock.SetColor(EmissiveColorId, color);
                propBlock.SetColor(EmissiveColorAltId, color);
            }
            else
            {
                propBlock.SetColor(EmissionColorId, Color.black);
                propBlock.SetColor(EmissiveColorId, Color.black);
                propBlock.SetColor(EmissiveColorAltId, Color.black);
            }

            r.SetPropertyBlock(propBlock);
        }
    }

    private void ResetFlash()
    {
        SetRenderersFlash(false, Color.black);
    }

    /// <summary>
    /// Coroutine tạo lực giật lùi vi mô ra sau rồi hồi nhanh về vị trí gốc.
    /// </summary>
    private IEnumerator MicroJoltRoutine(Vector3 pushDirection, float distance)
    {
        Vector3 originPos = originalLocalPosition;
        Vector3 targetPos = originPos + pushDirection * distance;

        float halfDuration = joltDuration * 0.5f;
        float elapsed = 0f;

        // Giật lùi ra sau
        while (elapsed < halfDuration)
        {
            transform.localPosition = Vector3.Lerp(originPos, targetPos, elapsed / halfDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }

        elapsed = 0f;
        // Bật nảy về vị trí ban đầu
        while (elapsed < halfDuration)
        {
            transform.localPosition = Vector3.Lerp(targetPos, originPos, elapsed / halfDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localPosition = originPos;
        activeJoltCoroutine = null;
    }

    [ContextMenu("⚡ Test Hiệu Ứng Trúng Đòn (Thường)")]
    public void TestTakeHitNormal()
    {
        PlayHitFeedback(null, null, null, false);
    }

    [ContextMenu("💥 Test Hiệu Ứng Trúng Đòn (Chí Mạng)")]
    public void TestTakeHitCrit()
    {
        PlayHitFeedback(null, null, null, true);
    }

    [ContextMenu("🔥 Test Hiệu Ứng Trúng Đòn (Hỏa - Cam Đỏ)")]
    public void TestTakeHitFire()
    {
        PlayHitFeedback(null, new Color(0.85f, 0.35f, 0.1f, 1f), null, false);
    }

    [ContextMenu("❄️ Test Hiệu Ứng Trúng Đòn (Băng - Xanh Tuyết)")]
    public void TestTakeHitIce()
    {
        PlayHitFeedback(null, new Color(0.2f, 0.6f, 0.85f, 1f), null, false);
    }
}
