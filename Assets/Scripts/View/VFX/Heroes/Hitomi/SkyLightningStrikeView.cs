using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX] Hiệu ứng Sét Giáng Từ Trên Trời Xuống (Sky-to-Ground Lightning Strike).
/// Tuân thủ quy chuẩn kỹ thuật .agents/rules/character_animation_and_vfx_system.md (Mục 4.A):
/// - Tọa độ bắt đầu: Bắn từ độ cao Y + 8 đến Y + 10 cắm thẳng xuống đất tại vị trí Target.RootPosition.
/// - Đồng bộ: Cột sét giáng cực mạnh + Nổ đất (Ground Impact) + Rung màn hình (Camera Shake).
/// </summary>
public class SkyLightningStrikeView : MonoBehaviour
{
    [Header("── Tham Chiếu Tia Sét ─────────────────────────────")]
    [Tooltip("Prefab hoặc component LightningArcView dùng để vẽ cột sét giáng")]
    [SerializeField] private LightningArcView lightningArcPrefab;

    [Header("── Cấu Hình Tọa Độ Trời Giáng ────────────────────")]
    [Tooltip("Độ cao trên trời giáng xuống (quy chuẩn 8m - 10m)")]
    [SerializeField] private float skyHeight = 9.0f;

    [Tooltip("Thời gian tồn tại của cột sét (giây)")]
    [SerializeField] private float strikeDuration = 0.25f;

    [Header("── Vòng Tròn Ma Pháp Dưới Chân (Magic Circle) ─────")]
    [Tooltip("Bật xuất hiện vòng tròn ma pháp dưới chân mục tiêu trước khi sét đánh xuống (Mặc định: TẮT, chỉ kích hoạt trên Ultimate)")]
    [SerializeField] private bool enableMagicCircle = false;

    [Tooltip("Prefab vòng tròn ma pháp (màu xanh cyan/blue)")]
    [SerializeField] private GameObject magicCirclePrefab;

    [Tooltip("Thời gian xuất hiện vòng tròn ma pháp trước khi sét đánh xuống (giây, ví dụ 0.25s - 0.35s)")]
    [SerializeField] private float preStrikeDelay = 0.3f;

    [Tooltip("Đường kính / Scale của vòng tròn ma pháp (mét)")]
    [SerializeField] private float magicCircleScale = 1.8f;

    [Header("── Tách Cột Sét Đa Mục Tiêu (Pool) ───────────────")]
    [Tooltip("Số cột sét tối đa tạo sẵn để giáng cùng lúc xuống nhiều mục tiêu")]
    [Range(2, 6)]
    [SerializeField] private int maxSimultaneousStrikes = 4;

    [Header("── Hiệu Ứng Nổ Mặt Đất (Ground Burst) ─────────────")]
    [Tooltip("Prefab nổ tia lửa nứt đất tại chân mục tiêu (RootSocket)")]
    [SerializeField] private GameObject groundImpactPrefab;

    [Tooltip("Thời gian tồn tại tự hủy của hiệu ứng nổ mặt đất (giây). Mặc định 2.0s để khói và tia lửa tan biến hoàn toàn.")]
    [SerializeField] private float groundImpactLifetime = 2.0f;

    [Header("── Rung Màn Hình (Camera Shake) ───────────────────")]
    [Tooltip("Có rung camera khi sét cắm đất không")]
    [SerializeField] private bool enableCameraShake = true;

    [Tooltip("Độ mạnh rung màn hình")]
    [SerializeField] private float shakeIntensity = 0.18f;

    [Tooltip("Thời gian rung màn hình (giây)")]
    [SerializeField] private float shakeDuration = 0.15f;

    private List<LightningArcView> strikePool = new List<LightningArcView>();
    private int poolIndex = 0;
    private Coroutine activeShakeCoroutine;

    private void Awake()
    {
        InitializePool();
    }

    public void SetArcPrefab(LightningArcView prefab)
    {
        if (lightningArcPrefab == null && prefab != null)
        {
            lightningArcPrefab = prefab;
            InitializePool();
        }
    }

    private void InitializePool()
    {
        if (lightningArcPrefab == null)
        {
            lightningArcPrefab = GetComponent<LightningArcView>();
        }

        if (lightningArcPrefab != null && strikePool.Count == 0)
        {
            for (int i = 0; i < maxSimultaneousStrikes; i++)
            {
                LightningArcView arc = Instantiate(lightningArcPrefab, transform);
                arc.gameObject.name = $"SkyStrike_Pooled_{i}";
                arc.gameObject.SetActive(true);
                strikePool.Add(arc);
            }
        }
    }

    private LightningArcView GetAvailableArc()
    {
        if (strikePool.Count == 0)
        {
            InitializePool();
            if (strikePool.Count == 0) return null;
        }

        LightningArcView arc = strikePool[poolIndex];
        poolIndex = (poolIndex + 1) % strikePool.Count;
        return arc;
    }

    /// <summary>
    /// Giáng 1 cột sét thẳng từ trên trời xuống đầu mục tiêu (có vòng tròn ma pháp báo trước).
    /// </summary>
    public void StrikeTarget(HeroCombatController target)
    {
        if (target == null) return;

        CharacterSockets sockets = target.GetComponent<CharacterSockets>();
        Vector3 groundPos = sockets != null ? sockets.RootPosition : target.transform.position;
        StrikePositions(new List<Vector3> { groundPos });
    }

    /// <summary>
    /// Giáng đồng thời nhiều cột sét từ trên trời xuống tất cả mục tiêu trong danh sách.
    /// Tự động sinh vòng tròn ma pháp màu xanh dưới chân mỗi mục tiêu trước khi sét đánh xuống.
    /// </summary>
    public void StrikeTargets(List<HeroCombatController> targets, bool includeDead = true)
    {
        if (targets == null || targets.Count == 0) return;

        List<Vector3> groundPositions = new List<Vector3>();

        for (int i = 0; i < targets.Count; i++)
        {
            HeroCombatController target = targets[i];
            if (target == null || (!includeDead && target.IsDead)) continue;

            CharacterSockets sockets = target.GetComponent<CharacterSockets>();
            Vector3 groundPos = sockets != null ? sockets.RootPosition : target.transform.position;
            groundPositions.Add(groundPos);
        }

        StrikePositions(groundPositions);
    }

    /// <summary>
    /// Giáng 1 cột sét xuống một tọa độ mặt đất bất kỳ trong không gian 3D.
    /// </summary>
    public void StrikePosition(Vector3 groundPos)
    {
        StrikePositions(new List<Vector3> { groundPos });
    }

    /// <summary>
    /// Giáng sét xuống danh sách tọa độ mặt đất:
    /// Nếu bật Magic Circle: Sinh vòng tròn ma pháp trước, chờ delay rồi mới đánh sét giáng xuống!
    /// </summary>
    public void StrikePositions(List<Vector3> groundPositions)
    {
        if (groundPositions == null || groundPositions.Count == 0) return;

        if (enableMagicCircle && magicCirclePrefab != null && preStrikeDelay > 0f)
        {
            StartCoroutine(StrikeSequenceWithMagicCircleRoutine(groundPositions));
        }
        else
        {
            ExecuteStrikesAtPositions(groundPositions);
        }
    }

    private IEnumerator StrikeSequenceWithMagicCircleRoutine(List<Vector3> groundPositions)
    {
        List<GameObject> spawnedCircles = new List<GameObject>();

        // 1. Sinh vòng tròn ma pháp màu xanh dưới chân mỗi mục tiêu
        for (int i = 0; i < groundPositions.Count; i++)
        {
            Vector3 circlePos = groundPositions[i] + Vector3.up * 0.02f;
            Quaternion circleRot = magicCirclePrefab.transform.rotation;
            if (circleRot == Quaternion.identity) circleRot = Quaternion.Euler(90f, 0f, 0f);

            GameObject circle = Instantiate(magicCirclePrefab, circlePos, circleRot);
            MagicCircleView view = circle.GetComponent<MagicCircleView>();
            if (view != null) view.SetTargetScale(magicCircleScale);
            else circle.transform.localScale = Vector3.one * magicCircleScale;

            spawnedCircles.Add(circle);
        }

        // 2. Chờ thời gian tụ khí / xoay vòng tròn ma pháp
        yield return new WaitForSeconds(preStrikeDelay);

        // 3. Sét giáng thẳng từ trên trời xuống tâm vòng tròn ma pháp!
        ExecuteStrikesAtPositions(groundPositions);

        // 4. Kích hoạt hiệu ứng bừng sáng & tan biến của vòng tròn ma pháp
        for (int i = 0; i < spawnedCircles.Count; i++)
        {
            GameObject circle = spawnedCircles[i];
            if (circle != null)
            {
                MagicCircleView circleView = circle.GetComponent<MagicCircleView>();
                if (circleView != null)
                {
                    circleView.OnLightningStruck();
                }
            }
        }
    }

    private void ExecuteStrikesAtPositions(List<Vector3> groundPositions)
    {
        bool hasStruckAny = false;

        for (int i = 0; i < groundPositions.Count; i++)
        {
            Vector3 groundPos = groundPositions[i];
            Vector3 skyPos = groundPos + Vector3.up * skyHeight;

            LightningArcView arc = GetAvailableArc();
            if (arc != null)
            {
                arc.FireLightning(skyPos, groundPos, strikeDuration);
                hasStruckAny = true;
            }

            if (groundImpactPrefab != null)
            {
                SpawnGroundImpact(groundPos);
            }
        }

        if (hasStruckAny && enableCameraShake)
        {
            TriggerCameraShake();
        }
    }

    [ContextMenu("⚡ Test: Sét Giáng + Vòng Tròn Ma Pháp")]
    public void TestStrikeWithMagicCircle()
    {
        Vector3 testPos = transform.position + transform.forward * 3.0f;
        StrikePosition(testPos);
    }

    private void SpawnGroundImpact(Vector3 groundPos)
    {
        if (groundImpactPrefab == null) return;

        GameObject impact = Instantiate(groundImpactPrefab, groundPos, Quaternion.identity);
        float lifetime = groundImpactLifetime > 0f ? groundImpactLifetime : CalculateMaxParticleDuration(impact);

        if (Application.isPlaying)
        {
            Destroy(impact, lifetime);
        }
        else
        {
            DestroyImmediate(impact);
        }
    }

    private float CalculateMaxParticleDuration(GameObject go)
    {
        if (go == null) return 2.0f;

        ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>();
        if (systems == null || systems.Length == 0) return 2.0f;

        float maxDuration = 0f;
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];
            if (ps == null) continue;

            ParticleSystem.MainModule main = ps.main;
            float duration = main.duration;
            float startLifetime = main.startLifetime.constantMax;
            if (startLifetime <= 0f) startLifetime = main.startLifetime.constant;
            if (startLifetime <= 0f) startLifetime = 1.0f;

            float total = duration + startLifetime;
            if (total > maxDuration) maxDuration = total;
        }

        return maxDuration > 0f ? maxDuration + 0.3f : 2.0f;
    }

    private void TriggerCameraShake()
    {
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            if (activeShakeCoroutine != null) StopCoroutine(activeShakeCoroutine);
            activeShakeCoroutine = StartCoroutine(CameraShakeRoutine(mainCam.transform, shakeDuration, shakeIntensity));
        }
    }

    private IEnumerator CameraShakeRoutine(Transform camTransform, float duration, float magnitude)
    {
        Vector3 originalPos = camTransform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;

            camTransform.localPosition = originalPos + new Vector3(x, y, 0f);

            elapsed += Time.deltaTime;
            yield return null;
        }

        camTransform.localPosition = originalPos;
        activeShakeCoroutine = null;
    }
}
