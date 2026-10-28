using System;
using UnityEngine;

/// <summary>
/// Chế độ quỹ đạo bay của viên đạn / vật thể phóng:
/// - Straight: Bắn thẳng tắp tới ngực mục tiêu (súng, phi tiêu nhanh, laser).
/// - Parabola: Bay theo đường cong hình Parabol (cung tên, ném dao, cầu lửa).
/// - MortarSkyDrop: Phóng vút lên trời rồi chúc thẳng đứng xuống người mục tiêu (pháo kích, thiên thạch, mưa tên).
/// </summary>
public enum ProjectileTrajectory
{
    Straight,
    Parabola,
    MortarSkyDrop
}

/// <summary>
/// [View / VFX / Common] Component điều hướng đạn bay chung cho TOÀN BỘ TƯỚNG ĐÁNH XA (Universal Projectile Bullet):
/// - Quỹ đạo bay đa dạng: Thẳng (Straight), Cầu vồng (Parabola), Rơi từ trời (MortarSkyDrop).
/// - Tự động xoay đầu đạn theo tiếp tuyến góc dốc của đường bay trong thời gian thực.
/// - Tự động theo dõi vị trí ngực (ChestSocket) của mục tiêu kể cả khi mục tiêu di chuyển/phản ứng.
/// - Kích hoạt hiệu ứng va đập (Hit Impact) và gọi Callback gây sát thương/hồi máu khi chạm đích.
/// </summary>
public class HeroProjectileBullet : MonoBehaviour
{
    [Header("── 1. Cấu Hình Tốc Độ & Quỹ Đạo ──────")]
    [Tooltip("Chế độ quỹ đạo bay mặc định")]
    [SerializeField] private ProjectileTrajectory defaultTrajectory = ProjectileTrajectory.Straight;

    [Tooltip("Tốc độ bay của viên đạn (m/s). Khuyến nghị 25 - 40 m/s")]
    [SerializeField] private float speed = 30f;

    [Tooltip("Độ cao đỉnh Parabol (mét) khi bay kiểu Parabola. Đặt = 0 nếu muốn bay thẳng.")]
    [SerializeField] private float arcHeight = 1.0f;

    [Tooltip("Tự động tăng độ cao parabol tỉ lệ theo cự ly")]
    [SerializeField] private bool scaleArcWithDistance = true;

    [Tooltip("Độ cao vút lên không trung của đạn pháo / mưa tên trước khi rơi xuống người mục tiêu (mét)")]
    [SerializeField] private float defaultMortarApexHeight = 7.5f;

    [Tooltip("Thời gian tồn tại tối đa trước khi tự hủy an toàn (giây)")]
    [SerializeField] private float maxLifetime = 4.0f;

    [Header("── 2. Hiệu Ứng Va Chạm Khi Trúng Đích (Hit Impact) ──")]
    [Tooltip("Prefab hiệu ứng nổ / tóe lửa / hồi máu khi đạn chạm ngực đối thủ (VD: VFX_HitSpark_Default)")]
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

    private ProjectileTrajectory currentTrajectory = ProjectileTrajectory.Straight;
    private float currentApexHeight = 7.5f;
    private Vector3 currentSpreadOffset = Vector3.zero;
    private GameObject overrideImpactPrefab = null;

    /// <summary>
    /// Phóng viên đạn theo cấu hình cơ bản (Tương thích ngược).
    /// </summary>
    public void Launch(Vector3 startPos, HeroCombatController target, Action onHit = null)
    {
        Launch(startPos, target, -1f, onHit, defaultTrajectory, arcHeight, Vector3.zero, null);
    }

    /// <summary>
    /// Phóng viên đạn bay thẳng tới ngực đối thủ.
    /// </summary>
    public void LaunchStraight(Vector3 startPos, HeroCombatController target, float customFlightDuration = -1f, Action onHit = null)
    {
        Launch(startPos, target, customFlightDuration, onHit, ProjectileTrajectory.Straight, 0f, Vector3.zero, null);
    }

    /// <summary>
    /// Phóng viên đạn bay theo đường cong Parabol vồng lên (cung tên, lựu đạn, phép cầu lửa).
    /// </summary>
    public void LaunchParabola(Vector3 startPos, HeroCombatController target, float customFlightDuration = -1f, Action onHit = null, float customArcHeight = -1f)
    {
        float arc = customArcHeight >= 0f ? customArcHeight : arcHeight;
        Launch(startPos, target, customFlightDuration, onHit, ProjectileTrajectory.Parabola, arc, Vector3.zero, null);
    }

    /// <summary>
    /// Phóng viên đạn vút lên trời rồi chúc thẳng đứng xuống người mục tiêu (pháo kích, thiên thạch, mưa tên).
    /// </summary>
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
        Launch(startPos, target, customFlightDuration, onHit, ProjectileTrajectory.MortarSkyDrop, apex, spreadOffset, customImpactPrefab);
    }

    /// <summary>
    /// Hàm phóng đạn tổng quát hỗ trợ đầy đủ các tham số quỹ đạo.
    /// </summary>
    public void Launch(
        Vector3 startPos,
        HeroCombatController target,
        float customFlightDuration,
        Action onHit,
        ProjectileTrajectory trajectory,
        float arcOrApexHeight,
        Vector3 spreadOffset,
        GameObject customImpact)
    {
        startPosition = startPos;
        transform.position = startPos;
        targetHero = target;
        onHitCallback = onHit;
        currentTrajectory = trajectory;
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

        // 1. Tính toán thời gian bay
        if (customFlightDuration > 0f)
        {
            flightDuration = Mathf.Max(0.04f, customFlightDuration);
        }
        else
        {
            if (currentTrajectory == ProjectileTrajectory.MortarSkyDrop)
            {
                // Đạn pháo vút lên trời rồi rơi xuống cần thời gian tự nhiên (0.55s - 1.2s)
                flightDuration = Mathf.Clamp(0.55f + distance * 0.035f, 0.55f, 1.2f);
            }
            else
            {
                flightDuration = Mathf.Max(0.05f, distance / Mathf.Max(1f, speed));
            }
        }

        // 2. Thiết lập góc quay ban đầu
        if (currentTrajectory == ProjectileTrajectory.MortarSkyDrop)
        {
            currentApexHeight = arcOrApexHeight > 0.01f ? arcOrApexHeight : defaultMortarApexHeight;
            Vector3 initialUpDir = Vector3.up * currentApexHeight + currentSpreadOffset * 0.5f;
            if (initialUpDir != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(initialUpDir);
            }
        }
        else
        {
            if (currentTrajectory == ProjectileTrajectory.Parabola)
            {
                float baseArc = arcOrApexHeight > 0.001f ? arcOrApexHeight : arcHeight;
                if (scaleArcWithDistance && baseArc > 0.001f)
                {
                    float distFactor = Mathf.Clamp(distance / 5.0f, 0.4f, 2.0f);
                    actualArcHeight = baseArc * distFactor;
                }
                else
                {
                    actualArcHeight = Mathf.Max(0f, baseArc);
                }
            }
            else
            {
                actualArcHeight = 0f;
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

        // Cập nhật vị trí mục tiêu theo thời gian thực
        if (targetHero != null && targetHero.gameObject.activeInHierarchy)
        {
            lastTargetPos = GetTargetHitPosition();
        }

        float t = Mathf.Clamp01(elapsedTime / flightDuration);

        if (currentTrajectory == ProjectileTrajectory.MortarSkyDrop)
        {
            UpdateMortarTrajectory(t);
        }
        else
        {
            UpdateStraightOrParabolaTrajectory(t);
        }

        // Khi t >= 1.0: Đã chạm mục tiêu!
        if (t >= 1.0f)
        {
            ExplodeAndDestroy(lastTargetPos, true);
        }
    }

    /// <summary>
    /// Cập nhật tọa độ và góc xoay của đạn theo quỹ đạo pháo vút lên trời rồi chúc thẳng đứng (Cubic Bezier).
    /// </summary>
    private void UpdateMortarTrajectory(float t)
    {
        Vector3 p0 = startPosition;
        Vector3 p3 = lastTargetPos;

        // P1: Bắn vút thẳng lên với độ cao đỉnh vòm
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

        // Đạo hàm B'(t) tính vector tiếp tuyến vận tốc để đầu đạn xoay tự nhiên:
        Vector3 tangent = 3f * uu * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * tt * (p3 - p2);
        if (tangent.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(tangent);
        }

        transform.position = currentPos;
    }

    /// <summary>
    /// Cập nhật quỹ đạo bay thẳng hoặc Parabol nhẹ.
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

        // 1. Sinh hiệu ứng nổ / va chạm
        GameObject prefabToSpawn = overrideImpactPrefab != null ? overrideImpactPrefab : hitImpactPrefab;
        if (prefabToSpawn != null)
        {
            Quaternion rot = Quaternion.identity;
            GameObject spark = Instantiate(prefabToSpawn, impactPosition, rot);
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
