using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX] Hiệu ứng Tia Laser Xuyên Cột (Column Piercing Continuous Laser Beam):
/// - Sử dụng 2 LineRenderer lồng nhau:
///   + Lõi trong (Core): Sợi mảnh, sáng rực trắng tinh (HDR Intensity cao).
///   + Hào quang ngoài (Aura): Dày hơn, mang màu sắc đặc trưng của chiêu thức (Xanh Neon, Đỏ, Vàng, Tím...).
/// - Cuộn Texture UV liên tục tạo cảm giác luồng năng lượng tuôn trào từ nòng súng tới cuối hàng.
/// - Gốc tia liên tục bám theo nòng súng (Muzzle / Weapon Socket) trong thời gian duy trì.
/// - Tự động định vị các điểm nổ va chạm (Impact Sparks) trên ngực của TẤT CẢ các mục tiêu đứng trên Cột.
/// - Điểm cuối (End Impact) vươn ra xa tận cuối hàng / biên sàn đấu.
/// - Tự động tạo Shader/Material Additive dự phòng nếu chưa gán trong Inspector (Zero Missing Ref).
/// </summary>
public class HeroColumnLaserBeam : MonoBehaviour
{
    [Header("── 1. Cấu Hình Thân Tia Laser (Beam Renderers) ──")]
    [Tooltip("LineRenderer cho lõi sáng bên trong (sáng trắng HDR)")]
    [SerializeField] private LineRenderer coreLine;

    [Tooltip("LineRenderer cho hào quang bên ngoài (màu kỹ năng/nguyên tố)")]
    [SerializeField] private LineRenderer auraLine;

    [Tooltip("Độ dày lõi tia sáng bên trong")]
    [SerializeField] private float coreWidth = 0.18f;

    [Tooltip("Độ dày hào quang bên ngoài")]
    [SerializeField] private float auraWidth = 0.55f;

    [Tooltip("Màu lõi bên trong (Khuyên dùng: Màu trắng rực)")]
    [SerializeField] private Color coreColor = Color.white;

    [Tooltip("Màu hào quang bên ngoài (Khuyên dùng: Xanh Neon, Đỏ Lửa, Tím Pháo...)")]
    [SerializeField] private Color auraColor = new Color(0.15f, 0.85f, 1f, 1f);

    [Tooltip("Tốc độ cuộn UV texture của tia laser (tạo chuyển động dòng năng lượng)")]
    [SerializeField] private float textureScrollSpeed = 12f;

    [Header("── 2. Hiệu Ứng Điểm Đầu & Điểm Cuối ───────────────")]
    [Tooltip("Hiệu ứng tụ sáng/lóe sáng tại nòng súng")]
    [SerializeField] private GameObject muzzleFlarePrefab;

    [Tooltip("Hiệu ứng nổ va chạm tại điểm cuối cùng của Cột (cuối sàn đấu)")]
    [SerializeField] private GameObject endImpactPrefab;

    [Tooltip("Prefab hiệu ứng tóe tia lửa bám trên ngực mỗi kẻ địch trên Cột")]
    [SerializeField] private GameObject targetImpactPrefab;

    private Transform activeLaunchTransform;
    private Vector3 activeEndPoint;
    private List<HeroCombatController> activeTargetsOnColumn = new List<HeroCombatController>();
    private List<GameObject> activeTargetImpactInstances = new List<GameObject>();

    private GameObject activeMuzzleFlareInstance;
    private GameObject activeEndImpactInstance;
    private bool isMuzzleFlareInstantiated = false;
    private bool isEndImpactInstantiated = false;

    private Coroutine activeChannelingCoroutine;
    private float currentTextureOffset = 0f;
    private bool isFiring = false;

    private static Material s_sharedLaserMaterial;

    private void Awake()
    {
        EnsureRenderersSetup();
    }

    private void EnsureRenderersSetup()
    {
        if (coreLine == null)
        {
            Transform coreT = transform.Find("CoreLine");
            if (coreT != null) coreLine = coreT.GetComponent<LineRenderer>();
            if (coreLine == null)
            {
                GameObject coreGo = new GameObject("CoreLine");
                coreGo.transform.SetParent(transform, false);
                coreLine = coreGo.AddComponent<LineRenderer>();
            }
        }

        if (auraLine == null)
        {
            Transform auraT = transform.Find("AuraLine");
            if (auraT != null) auraLine = auraT.GetComponent<LineRenderer>();
            if (auraLine == null)
            {
                GameObject auraGo = new GameObject("AuraLine");
                auraGo.transform.SetParent(transform, false);
                auraLine = auraGo.AddComponent<LineRenderer>();
            }
        }

        ConfigureLineRenderer(coreLine, coreWidth, coreColor, 1);
        ConfigureLineRenderer(auraLine, auraWidth, auraColor, 0);

        coreLine.enabled = false;
        auraLine.enabled = false;

        // Vô hiệu hóa và xóa sạch các ParticleSystem con sẵn có trong Prefab để tránh tự phát hạt
        Transform childMuzzle = transform.Find("MuzzleFlare");
        if (childMuzzle != null)
        {
            StopAndClearParticleSystems(childMuzzle.gameObject);
            childMuzzle.gameObject.SetActive(false);
        }

        Transform childEnd = transform.Find("EndImpact");
        if (childEnd != null)
        {
            StopAndClearParticleSystems(childEnd.gameObject);
            childEnd.gameObject.SetActive(false);
        }
    }

    private void ConfigureLineRenderer(LineRenderer line, float width, Color color, int sortingOrder)
    {
        if (line == null) return;

        line.useWorldSpace = true;
        line.positionCount = 2;
        line.startWidth = width;
        line.endWidth = width;
        line.startColor = color;
        line.endColor = color;
        line.textureMode = LineTextureMode.Tile;
        line.alignment = LineAlignment.View;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = sortingOrder;

        if (line.sharedMaterial == null)
        {
            line.sharedMaterial = GetOrCreateSharedLaserMaterial();
        }
    }

    private static Material GetOrCreateSharedLaserMaterial()
    {
        if (s_sharedLaserMaterial != null) return s_sharedLaserMaterial;

        // Ưu tiên Shader URP Unlit hoặc Particles Unlit Additive
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Mobile/Particles/Additive")
            ?? Shader.Find("Sprites/Default");

        s_sharedLaserMaterial = new Material(shader);
        s_sharedLaserMaterial.name = "M_UniversalLaserBeam_Additive";

        // Thiết lập Blend Mode Additive để ánh sáng cộng gộp rực rỡ
        if (s_sharedLaserMaterial.HasProperty("_Surface")) s_sharedLaserMaterial.SetFloat("_Surface", 1f); // Transparent
        if (s_sharedLaserMaterial.HasProperty("_Blend")) s_sharedLaserMaterial.SetFloat("_Blend", 1f);     // Additive
        if (s_sharedLaserMaterial.HasProperty("_SrcBlend")) s_sharedLaserMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (s_sharedLaserMaterial.HasProperty("_DstBlend")) s_sharedLaserMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (s_sharedLaserMaterial.HasProperty("_ZWrite")) s_sharedLaserMaterial.SetInt("_ZWrite", 0);

        s_sharedLaserMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 100;
        return s_sharedLaserMaterial;
    }

    /// <summary>
    /// Kích hoạt xả chùm tia laser duy trì (Channeling Beam) từ nòng súng xuyên suốt cột.
    /// </summary>
    /// <param name="launchTransform">Điểm neo nòng súng (bám theo realtime)</param>
    /// <param name="endPoint">Điểm cuối hàng</param>
    /// <param name="targetsOnColumn">Danh sách toàn bộ kẻ địch đứng trên cột đó</param>
    /// <param name="duration">Thời gian duy trì (giây)</param>
    /// <param name="onComplete">Callback khi kết thúc</param>
    public void FireBeam(
        Transform launchTransform,
        Vector3 endPoint,
        List<HeroCombatController> targetsOnColumn,
        float duration = 1.2f,
        Action onComplete = null)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        EnsureRenderersSetup();

        if (activeChannelingCoroutine != null)
        {
            StopCoroutine(activeChannelingCoroutine);
            activeChannelingCoroutine = null;
        }

        activeLaunchTransform = launchTransform;
        activeEndPoint = endPoint;
        activeTargetsOnColumn = targetsOnColumn != null ? new List<HeroCombatController>(targetsOnColumn) : new List<HeroCombatController>();

        activeChannelingCoroutine = StartCoroutine(ChannelingRoutine(duration, onComplete));
    }

    /// <summary>
    /// Bắt đầu xả tia laser liên tục không giới hạn thời gian (chờ sự kiện StopBeam ngắt).
    /// </summary>
    public void StartContinuousBeam(Transform launchTransform, Vector3 endPoint, List<HeroCombatController> targetsOnColumn)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        EnsureRenderersSetup();

        if (activeChannelingCoroutine != null)
        {
            StopCoroutine(activeChannelingCoroutine);
            activeChannelingCoroutine = null;
        }

        activeLaunchTransform = launchTransform;
        activeEndPoint = endPoint;
        activeTargetsOnColumn = targetsOnColumn != null ? new List<HeroCombatController>(targetsOnColumn) : new List<HeroCombatController>();

        activeChannelingCoroutine = StartCoroutine(ContinuousRoutine());
    }

    /// <summary>
    /// Ngắt tia laser với hiệu ứng mờ dần (Fade out).
    /// </summary>
    public void StopBeam(float fadeDuration = 0.12f)
    {
        if (!isFiring) return;

        if (activeChannelingCoroutine != null)
        {
            StopCoroutine(activeChannelingCoroutine);
            activeChannelingCoroutine = null;
        }

        if (fadeDuration <= 0f)
        {
            CleanupAllVfx();
        }
        else
        {
            StartCoroutine(FadeOutRoutine(fadeDuration));
        }
    }

    private IEnumerator ChannelingRoutine(float duration, Action onComplete)
    {
        isFiring = true;
        SetupVfxElements();

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            UpdateBeamPositionsAndVfx();
            yield return null;
        }

        yield return FadeOutRoutine(0.12f);
        onComplete?.Invoke();
    }

    private IEnumerator ContinuousRoutine()
    {
        isFiring = true;
        SetupVfxElements();

        while (isFiring)
        {
            UpdateBeamPositionsAndVfx();
            yield return null;
        }
    }

    private void SetupVfxElements()
    {
        Vector3 startPos = activeLaunchTransform != null ? activeLaunchTransform.position : transform.position;

        // 1. Cập nhật vị trí ban đầu của 2 LineRenderer
        coreLine.SetPosition(0, startPos);
        coreLine.SetPosition(1, activeEndPoint);
        auraLine.SetPosition(0, startPos);
        auraLine.SetPosition(1, activeEndPoint);

        coreLine.startWidth = coreWidth;
        coreLine.endWidth = coreWidth;
        auraLine.startWidth = auraWidth;
        auraLine.endWidth = auraWidth;

        coreLine.enabled = true;
        auraLine.enabled = true;

        Vector3 beamDir = activeEndPoint - startPos;
        Quaternion beamRot = beamDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(beamDir) : Quaternion.identity;

        // 2. Muzzle Flare tại nòng súng
        SetupMuzzleFlare(startPos, beamRot);

        // 3. End Impact tại điểm cuối cột
        SetupEndImpact(activeEndPoint, beamDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(-beamDir) : Quaternion.identity);

        // 4. Sinh hiệu ứng nổ tóe tia lửa trên ngực của TỪNG KẺ ĐỊCH trong cột
        SetupTargetImpacts();
    }

    private void SetupMuzzleFlare(Vector3 pos, Quaternion rot)
    {
        // Kiểm tra xem muzzleFlarePrefab có phải là child của Prefab không
        Transform childMuzzle = transform.Find("MuzzleFlare");
        if (childMuzzle != null || (muzzleFlarePrefab != null && muzzleFlarePrefab.transform.IsChildOf(transform)))
        {
            activeMuzzleFlareInstance = (childMuzzle != null) ? childMuzzle.gameObject : muzzleFlarePrefab;
            isMuzzleFlareInstantiated = false;
            activeMuzzleFlareInstance.transform.position = pos;
            activeMuzzleFlareInstance.transform.rotation = rot;
            activeMuzzleFlareInstance.SetActive(true);
            PlayParticleSystems(activeMuzzleFlareInstance);
        }
        else if (muzzleFlarePrefab != null)
        {
            if (activeMuzzleFlareInstance == null)
            {
                activeMuzzleFlareInstance = Instantiate(muzzleFlarePrefab, pos, rot);
                isMuzzleFlareInstantiated = true;
            }
            else
            {
                activeMuzzleFlareInstance.transform.position = pos;
                activeMuzzleFlareInstance.transform.rotation = rot;
                activeMuzzleFlareInstance.SetActive(true);
            }
            PlayParticleSystems(activeMuzzleFlareInstance);
        }
    }

    private void SetupEndImpact(Vector3 pos, Quaternion rot)
    {
        // Kiểm tra xem endImpactPrefab có phải là child của Prefab không
        Transform childEnd = transform.Find("EndImpact");
        if (childEnd != null || (endImpactPrefab != null && endImpactPrefab.transform.IsChildOf(transform)))
        {
            activeEndImpactInstance = (childEnd != null) ? childEnd.gameObject : endImpactPrefab;
            isEndImpactInstantiated = false;
            activeEndImpactInstance.transform.position = pos;
            activeEndImpactInstance.transform.rotation = rot;
            activeEndImpactInstance.SetActive(true);
            PlayParticleSystems(activeEndImpactInstance);
        }
        else if (endImpactPrefab != null)
        {
            if (activeEndImpactInstance == null)
            {
                activeEndImpactInstance = Instantiate(endImpactPrefab, pos, rot);
                isEndImpactInstantiated = true;
            }
            else
            {
                activeEndImpactInstance.transform.position = pos;
                activeEndImpactInstance.transform.rotation = rot;
                activeEndImpactInstance.SetActive(true);
            }
            PlayParticleSystems(activeEndImpactInstance);
        }
    }

    private void SetupTargetImpacts()
    {
        ClearTargetImpacts();

        if (targetImpactPrefab == null || activeTargetsOnColumn == null) return;

        Vector3 startPos = activeLaunchTransform != null ? activeLaunchTransform.position : transform.position;

        for (int i = 0; i < activeTargetsOnColumn.Count; i++)
        {
            var target = activeTargetsOnColumn[i];
            if (target != null && !target.IsDead)
            {
                Vector3 chestPos = GetTargetChestPosition(target);
                Vector3 awayDir = chestPos - startPos;
                Quaternion impactRot = awayDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(awayDir) : Quaternion.identity;
                GameObject spark = Instantiate(targetImpactPrefab, chestPos, impactRot, target.transform);
                PlayParticleSystems(spark);
                activeTargetImpactInstances.Add(spark);
            }
        }
    }

    private void UpdateBeamPositionsAndVfx()
    {
        Vector3 startPos = activeLaunchTransform != null ? activeLaunchTransform.position : transform.position;

        // 1. Cập nhật tọa độ 2 đầu của LineRenderer
        coreLine.SetPosition(0, startPos);
        coreLine.SetPosition(1, activeEndPoint);
        auraLine.SetPosition(0, startPos);
        auraLine.SetPosition(1, activeEndPoint);

        // 2. Cuộn Texture UV tạo cảm giác năng lượng phóng đi cực nhanh
        currentTextureOffset -= Time.deltaTime * textureScrollSpeed;
        if (coreLine.sharedMaterial != null) coreLine.sharedMaterial.mainTextureOffset = new Vector2(currentTextureOffset, 0);
        if (auraLine.sharedMaterial != null) auraLine.sharedMaterial.mainTextureOffset = new Vector2(currentTextureOffset * 0.85f, 0);

        // 3. Cập nhật Muzzle Flare bám nòng súng
        if (activeMuzzleFlareInstance != null && activeMuzzleFlareInstance.activeSelf)
        {
            activeMuzzleFlareInstance.transform.position = startPos;
        }

        // 4. Cập nhật End Impact
        if (activeEndImpactInstance != null && activeEndImpactInstance.activeSelf)
        {
            activeEndImpactInstance.transform.position = activeEndPoint;
        }

        // 5. Cập nhật các điểm tóe tia lửa bám ngực từng kẻ địch trên cột
        for (int i = 0; i < activeTargetsOnColumn.Count; i++)
        {
            var target = activeTargetsOnColumn[i];
            if (i < activeTargetImpactInstances.Count && activeTargetImpactInstances[i] != null)
            {
                if (target != null && !target.IsDead)
                {
                    activeTargetImpactInstances[i].transform.position = GetTargetChestPosition(target);
                }
                else
                {
                    activeTargetImpactInstances[i].SetActive(false);
                }
            }
        }
    }

    private IEnumerator FadeOutRoutine(float fadeDuration)
    {
        float elapsed = 0f;
        float startCoreW = coreWidth;
        float startAuraW = auraWidth;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / fadeDuration;
            float factor = Mathf.Lerp(1f, 0f, t);

            if (coreLine != null)
            {
                coreLine.startWidth = startCoreW * factor;
                coreLine.endWidth = startCoreW * factor;
            }
            if (auraLine != null)
            {
                auraLine.startWidth = startAuraW * factor;
                auraLine.endWidth = startAuraW * factor;
            }

            yield return null;
        }

        CleanupAllVfx();
        activeChannelingCoroutine = null;
    }

    /// <summary>
    /// Thu hồi và dọn dẹp sạch sẽ 100% tất cả LineRenderer, MuzzleFlare, EndImpact, và TargetImpacts.
    /// </summary>
    private void CleanupAllVfx()
    {
        isFiring = false;

        // 1. Tắt 2 LineRenderer
        if (coreLine != null)
        {
            coreLine.enabled = false;
            coreLine.startWidth = coreWidth;
            coreLine.endWidth = coreWidth;
        }
        if (auraLine != null)
        {
            auraLine.enabled = false;
            auraLine.startWidth = auraWidth;
            auraLine.endWidth = auraWidth;
        }

        // 2. Dọn sạch Muzzle Flare
        if (activeMuzzleFlareInstance != null)
        {
            StopAndClearParticleSystems(activeMuzzleFlareInstance);
            if (isMuzzleFlareInstantiated)
            {
                Destroy(activeMuzzleFlareInstance);
                activeMuzzleFlareInstance = null;
            }
            else
            {
                activeMuzzleFlareInstance.SetActive(false);
            }
        }

        Transform childMuzzle = transform.Find("MuzzleFlare");
        if (childMuzzle != null && childMuzzle.gameObject != activeMuzzleFlareInstance)
        {
            StopAndClearParticleSystems(childMuzzle.gameObject);
            childMuzzle.gameObject.SetActive(false);
        }

        // 3. Dọn sạch End Impact
        if (activeEndImpactInstance != null)
        {
            StopAndClearParticleSystems(activeEndImpactInstance);
            if (isEndImpactInstantiated)
            {
                Destroy(activeEndImpactInstance);
                activeEndImpactInstance = null;
            }
            else
            {
                activeEndImpactInstance.SetActive(false);
            }
        }

        Transform childEnd = transform.Find("EndImpact");
        if (childEnd != null && childEnd.gameObject != activeEndImpactInstance)
        {
            StopAndClearParticleSystems(childEnd.gameObject);
            childEnd.gameObject.SetActive(false);
        }

        // 4. Xóa sạch các điểm nổ ngực quái
        ClearTargetImpacts();

        // 5. Tắt GameObject của Laser Prefab để không tồn tại ngầm trong cảnh
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    private void PlayParticleSystems(GameObject go)
    {
        if (go == null) return;
        ParticleSystem[] particleSystems = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            var ps = particleSystems[i];
            if (ps != null)
            {
                ps.Clear(true);
                ps.Play(true);
            }
        }
    }

    private void StopAndClearParticleSystems(GameObject go)
    {
        if (go == null) return;
        ParticleSystem[] particleSystems = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            var ps = particleSystems[i];
            if (ps != null)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Clear(true);
            }
        }
    }

    private void ClearTargetImpacts()
    {
        for (int i = 0; i < activeTargetImpactInstances.Count; i++)
        {
            var spark = activeTargetImpactInstances[i];
            if (spark != null)
            {
                StopAndClearParticleSystems(spark);
                Destroy(spark);
            }
        }
        activeTargetImpactInstances.Clear();
    }

    private Vector3 GetTargetChestPosition(HeroCombatController target)
    {
        if (target == null) return Vector3.zero;

        CharacterSockets sockets = target.GetComponent<CharacterSockets>() ?? target.GetComponentInChildren<CharacterSockets>();
        if (sockets != null && sockets.ChestSocket != null && sockets.ChestSocket != target.transform)
        {
            return sockets.ChestPosition;
        }

        return target.transform.position + Vector3.up * 1.15f;
    }

    private void OnDisable()
    {
        CleanupAllVfx();
    }
}
