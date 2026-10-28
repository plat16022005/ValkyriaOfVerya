using System;
using UnityEngine;

/// <summary>
/// Chế độ quỹ đạo bay của viên đạn tướng Irina:
/// - Straight: Đạn súng bắn thẳng tắp tới ngực mục tiêu (Đánh Thường).
/// - Parabola: Đạn bay theo đường cong Parabol nhẹ.
/// - MortarSkyDrop: Đạn pháo bay vút lên trời rồi rơi thẳng đứng/chúc xuống người mục tiêu (Chiến Kỹ & Tuyệt Kỹ).
/// </summary>
public enum IrinaBulletTrajectory
{
    Straight,
    Parabola,
    MortarSkyDrop
}

/// <summary>
/// [View / VFX / Hero] Quản lý hiệu ứng đạn bay của tướng Irina:
/// - Đánh Thường (Normal Attack): Đạn súng bay thẳng tắp từ nòng súng (WeaponSocket) tới ngực mục tiêu (ChestSocket).
/// - Chiến Kỹ & Tuyệt Kỹ (ActiveSkill & UltimateSkill): Đạn pháo bay vút lên trời cao rồi rơi thẳng đứng xuống người mục tiêu (Mortar).
/// - Đầu đạn luôn tự động xoay tiếp tuyến theo hướng bay (ngửa lên khi bắn, chúi thẳng xuống khi rơi trúng đích).
/// - Kích hoạt hiệu ứng tóe lửa/hồi phục (Hit Impact) và gọi Callback khi đạn găm trúng đích.
/// </summary>
public class IrinaVFXNormalAttack : MonoBehaviour
{
    [Header("── 1. Cấu Hình Tốc Độ & Quỹ Đạo Thường ─────")]
    [Tooltip("Tốc độ bay của viên đạn (m/s). Khuyến nghị 28 - 35 m/s")]
    [SerializeField] private float speed = 28f;

    [Tooltip("Độ cao vồng lên của đường đạn (đơn vị: mét). Mặc định = 0 để đạn bay thẳng tắp từ nòng súng đến ngực mục tiêu (khuyên dùng cho súng).")]
    [SerializeField] private float arcHeight = 0f;

    [Tooltip("Tự động tăng độ cao parabol tỉ lệ theo cự ly bắn (chỉ kích hoạt nếu arcHeight > 0)")]
    [SerializeField] private bool scaleArcWithDistance = false;

    [Tooltip("Thời gian tồn tại tối đa trước khi tự hủy an toàn (giây)")]
    [SerializeField] private float maxLifetime = 4.0f;

    [Header("── 2. Cấu Hình Đạn Pháo Rơi Từ Trên Trời (Mortar) ─")]
    [Tooltip("Độ cao vút lên không trung của đạn pháo trước khi rơi xuống người mục tiêu (đơn vị: mét)")]
    [SerializeField] private float defaultMortarApexHeight = 7.5f;

    [Header("── 3. Hiệu Ứng Va Chạm Khi Trúng Đích (Hit Impact) ──")]
    [Tooltip("Prefab hiệu ứng tóe lửa khi đạn găm trúng ngực đối thủ (VD: VFX_HitSpark_Default)")]
    [SerializeField] private GameObject hitImpactPrefab;

    [Tooltip("Thời gian tồn tại của hiệu ứng va chạm (giây)")]
    [SerializeField] private float hitImpactLifetime = 0.6f;

    private Vector3 startPosition;
    private HeroCombatController targetHero;
    private CharacterSockets targetSockets;
    private Vector3 lastTargetPos;
    private Action onHitCallback;

    private bool isFlying = false;
    private float flightDuration = 0.3f;
    private float elapsedTime = 0f;
    private float actualArcHeight = 0f;

    // Quỹ đạo Mortar Sky Drop
    private IrinaBulletTrajectory currentTrajectory = IrinaBulletTrajectory.Straight;
    private float currentApexHeight = 7.5f;
    private Vector3 currentSpreadOffset = Vector3.zero;
    private GameObject overrideImpactPrefab = null;

    /// <summary>
    /// Bắt đầu phóng viên đạn bay thẳng tắp từ họng súng (WeaponSocket) tới ngực mục tiêu (ChestSocket) - Dành cho Đánh Thường.
    /// </summary>
    /// <param name="startPos">Tọa độ họng súng (WeaponSocket)</param>
    /// <param name="target">Mục tiêu kẻ địch</param>
    /// <param name="customFlightDuration">Thời gian bay chỉ định theo Frame (giây). Nếu <= 0, tự tính theo cự ly / speed.</param>
    /// <param name="onHit">Callback kích hoạt khi đạn chạm đích</param>
    public void Launch(Vector3 startPos, HeroCombatController target, float customFlightDuration = -1f, Action onHit = null)
    {
        LaunchInternal(startPos, target, customFlightDuration, onHit, IrinaBulletTrajectory.Straight, 0f, Vector3.zero, null);
    }

    /// <summary>
    /// Bắt đầu phóng viên đạn pháo vút lên trời rồi rơi thẳng đứng xuống người mục tiêu - Dành cho Chiến Kỹ & Tuyệt Kỹ.
    /// </summary>
    /// <param name="startPos">Tọa độ họng súng (WeaponSocket)</param>
    /// <param name="target">Mục tiêu (đồng đội nhận hồi máu hoặc kẻ địch)</param>
    /// <param name="customFlightDuration">Thời gian bay chỉ định theo Frame (giây). Nếu <= 0, tự tính theo cự ly / speed.</param>
    /// <param name="onHit">Callback kích hoạt khi đạn chạm đích</param>
    /// <param name="apexHeight">Độ cao vút lên không trung (mét)</param>
    /// <param name="spreadOffset">Độ tản ngang để nhiều viên đạn bắn cùng lúc không trùng nhau</param>
    /// <param name="customImpactPrefab">Prefab hiệu ứng nổ/hồi máu riêng biệt khi trúng đích (nếu có)</param>
    public void LaunchMortar(
        Vector3 startPos,
        HeroCombatController target,
        float customFlightDuration = -1f,
        Action onHit = null,
        float apexHeight = 7.5f,
        Vector3 spreadOffset = default,
        GameObject customImpactPrefab = null)
    {
        float apex = apexHeight > 0.01f ? apexHeight : defaultMortarApexHeight;
        LaunchInternal(startPos, target, customFlightDuration, onHit, IrinaBulletTrajectory.MortarSkyDrop, apex, spreadOffset, customImpactPrefab);
    }

    private void LaunchInternal(
        Vector3 startPos,
        HeroCombatController target,
        float customFlightDuration,
        Action onHit,
        IrinaBulletTrajectory trajectory,
        float apexHeight,
        Vector3 spreadOffset,
        GameObject customImpact)
    {
        startPosition = startPos;
        transform.position = startPos;
        targetHero = target;
        onHitCallback = onHit;
        currentTrajectory = trajectory;
        currentApexHeight = apexHeight;
        currentSpreadOffset = spreadOffset;
        overrideImpactPrefab = customImpact;
        elapsedTime = 0f;
        isFlying = true;

        if (target != null)
        {
            targetSockets = target.GetComponent<CharacterSockets>() ?? target.GetComponentInChildren<CharacterSockets>();
            lastTargetPos = GetTargetHitPosition();
        }
        else
        {
            Vector3 forwardDir = transform.forward;
            forwardDir.y = 0f;
            if (forwardDir.sqrMagnitude < 0.001f) forwardDir = Vector3.forward;
            forwardDir.Normalize();

            lastTargetPos = startPos + forwardDir * 8f;
            lastTargetPos.y = startPos.y;
        }

        float distance = Vector3.Distance(startPosition, lastTargetPos);

        // Tính thời gian bay
        if (customFlightDuration > 0f)
        {
            flightDuration = Mathf.Max(0.04f, customFlightDuration);
        }
        else
        {
            if (currentTrajectory == IrinaBulletTrajectory.MortarSkyDrop)
            {
                // Đạn pháo cần thời gian vút lên trời rồi rơi xuống (khoảng 0.55s - 0.9s tùy cự ly)
                flightDuration = Mathf.Clamp(0.55f + distance * 0.035f, 0.55f, 1.2f);
            }
            else
            {
                flightDuration = Mathf.Max(0.05f, distance / Mathf.Max(1f, speed));
            }
        }

        if (currentTrajectory == IrinaBulletTrajectory.MortarSkyDrop)
        {
            // Ban đầu xoay đầu đạn hướng thẳng lên trời (với góc xòe nhẹ theo spread)
            Vector3 initialUpDir = Vector3.up * currentApexHeight + currentSpreadOffset * 0.5f;
            if (initialUpDir != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(initialUpDir);
            }
        }
        else
        {
            // Quỹ đạo thẳng / Parabol thông thường
            if (scaleArcWithDistance && arcHeight > 0.001f)
            {
                float distFactor = Mathf.Clamp(distance / 5.0f, 0.4f, 2.0f);
                actualArcHeight = arcHeight * distFactor;
            }
            else
            {
                actualArcHeight = Mathf.Max(0f, arcHeight);
            }

            Vector3 initialDir = (lastTargetPos - startPosition);
            if (actualArcHeight > 0.001f)
            {
                initialDir += Vector3.up * (4f * actualArcHeight);
            }

            if (initialDir != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(initialDir);
            }
        }

        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!isFlying) return;

        elapsedTime += Time.deltaTime;

        // Tự hủy an toàn nếu quá thời gian tối đa
        if (elapsedTime >= maxLifetime)
        {
            ExplodeAndDestroy(transform.position, false);
            return;
        }

        // Cập nhật vị trí mục tiêu thời gian thực
        if (targetHero != null && targetHero.gameObject.activeInHierarchy)
        {
            lastTargetPos = GetTargetHitPosition();
        }

        float t = Mathf.Clamp01(elapsedTime / flightDuration);

        if (currentTrajectory == IrinaBulletTrajectory.MortarSkyDrop)
        {
            UpdateMortarTrajectory(t);
        }
        else
        {
            UpdateStraightOrParabolaTrajectory(t);
        }

        // Khi tiến độ hoàn thành (t >= 1) -> ĐÃ RƠI TRÚNG NGƯỜI MỤC TIÊU!
        if (t >= 1.0f)
        {
            ExplodeAndDestroy(lastTargetPos, true);
        }
    }

    /// <summary>
    /// Cập nhật tọa độ và góc xoay của đạn theo quỹ đạo pháo vút lên trời rồi rơi thẳng đứng (Cubic Bezier).
    /// P0: Họng súng Irina
    /// P1: Đỉnh bắn vút lên cao từ nòng súng (hướng lên trên)
    /// P2: Đỉnh treo lơ lửng trên đầu mục tiêu (chuẩn bị bổ nhào)
    /// P3: Ngực/Người của mục tiêu
    /// </summary>
    private void UpdateMortarTrajectory(float t)
    {
        Vector3 p0 = startPosition;
        Vector3 p3 = lastTargetPos;

        // P1: Bắn vút thẳng lên từ nòng súng với độ cao đỉnh vòm
        Vector3 p1 = p0 + Vector3.up * (currentApexHeight * 0.9f) + currentSpreadOffset * 0.4f;

        // P2: Lơ lửng ngay phía trên đầu mục tiêu kèm độ tản ngang
        Vector3 p2 = p3 + Vector3.up * currentApexHeight + currentSpreadOffset;

        // Công thức Cubic Bezier B(t):
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;
        float uuu = uu * u;
        float ttt = tt * t;

        Vector3 currentPos = uuu * p0 + 3f * uu * t * p1 + 3f * u * tt * p2 + ttt * p3;

        // Đạo hàm B'(t) tính vector tiếp tuyến vận tốc:
        // Tại t = 0: Tiếp tuyến hướng lên trời (bắn vút lên).
        // Tại t = 1: Tiếp tuyến hướng thẳng đứng xuống dưới (cắm đầu rơi xuống người mục tiêu).
        Vector3 tangent = 3f * uu * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * tt * (p3 - p2);

        if (tangent.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(tangent);
        }

        transform.position = currentPos;
    }

    /// <summary>
    /// Cập nhật quỹ đạo bay thẳng hoặc Parabol nhẹ (Đánh Thường).
    /// </summary>
    private void UpdateStraightOrParabolaTrajectory(float t)
    {
        Vector3 linearPos = Vector3.Lerp(startPosition, lastTargetPos, t);
        float parabolaHeight = actualArcHeight > 0.001f ? 4f * actualArcHeight * t * (1f - t) : 0f;
        Vector3 currentPos = linearPos + Vector3.up * parabolaHeight;

        Vector3 moveDir = actualArcHeight > 0.001f
            ? (lastTargetPos - startPosition) + Vector3.up * (4f * actualArcHeight * (1f - 2f * t))
            : (lastTargetPos - startPosition);

        if (moveDir.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(moveDir);
        }

        transform.position = currentPos;
    }

    private Vector3 GetTargetHitPosition()
    {
        if (targetSockets != null && targetSockets.ChestSocket != null && targetSockets.ChestSocket != targetSockets.transform)
        {
            Vector3 chestPos = targetSockets.ChestPosition;
            float rootY = targetSockets.transform.position.y;
            if (chestPos.y > rootY + 0.3f && chestPos.y < rootY + 2.5f)
            {
                return chestPos;
            }
        }

        if (targetHero != null)
        {
            return targetHero.transform.position + Vector3.up * 1.1f;
        }

        return lastTargetPos;
    }

    private void ExplodeAndDestroy(Vector3 impactPosition, bool triggerCallback)
    {
        isFlying = false;

        // 1. Sinh hiệu ứng va chạm/hồi phục tại người mục tiêu
        GameObject prefabToSpawn = overrideImpactPrefab != null ? overrideImpactPrefab : hitImpactPrefab;
        if (prefabToSpawn != null)
        {
            GameObject spark = Instantiate(prefabToSpawn, impactPosition, Quaternion.identity);
            Destroy(spark, hitImpactLifetime);
        }

        // 2. Kích hoạt Callback trúng đích
        if (triggerCallback)
        {
            onHitCallback?.Invoke();
        }

        // 3. Tự hủy đạn
        Destroy(gameObject);
    }
}
