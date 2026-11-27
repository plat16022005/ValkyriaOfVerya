using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// [View] Quản lý hiệu ứng thị giác cho Tuyệt Kỹ (Ultimate):
/// <para>
/// 1. <b>Làm Tối Không Gian (Environment Dimming)</b>: Giảm độ sáng của Directional Light và Ambient Light về mức tối sâu.
/// </para>
/// <para>
/// 2. <b>Đèn Rọi Sân Khấu (Spotlight)</b>: Chiếu chùm sáng nón từ trên trời rọi thẳng vào nhân vật đang thi triển Tuyệt Kỹ.
/// </para>
/// <para>
/// 3. <b>Bám Theo Chuyển Động (Dynamic Tracking)</b>: Đèn rọi tự động di chuyển bám sát theo Tướng khi tướng lướt tới mục tiêu (MoveUp) và lướt về (MoveDown).
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class UltimateSpotlightView : MonoBehaviour
{
    private static UltimateSpotlightView s_instance;
    public static UltimateSpotlightView Instance
    {
        get
        {
            if (s_instance == null)
            {
                s_instance = FindFirstObjectByType<UltimateSpotlightView>();
                if (s_instance == null)
                {
                    GameObject go = new GameObject("[UltimateSpotlightView]");
                    s_instance = go.AddComponent<UltimateSpotlightView>();
                }
            }
            return s_instance;
        }
        private set => s_instance = value;
    }

    [Header("── 1. Đèn Mặt Trời Chính (Directional Light) ──────────────────")]
    [Tooltip("Đèn Directional Light chính của Scene (để trống script sẽ tự tìm trong Scene)")]
    [SerializeField] private Light mainDirectionalLight;

    [Tooltip("Cường độ Directional Light khi bị làm tối (Khuyên dùng: 0 = tắt hẳn mặt trời, loại bỏ 100% ánh sáng nâu/vàng)")]
    [Range(0f, 1f)]
    [SerializeField] private float dimmedLightIntensity = 0f;

    [Tooltip("Tắt tất cả các đèn phụ khác trong Scene khi đang nộ (đảm bảo bóng tối tuyệt đối)")]
    [SerializeField] private bool dimAllOtherLights = true;

    [Header("── 2. Xử Lý Bầu Trời & Không Gian Hư Vô (Void Background) ────")]
    [Tooltip("Camera chính cần đổi nền tối (để trống script sẽ tự tìm Camera.main)")]
    [SerializeField] private Camera targetCamera;

    [Tooltip("Chuyển nền trời Skybox thành không gian hư vô tối sâu (loại bỏ hoàn toàn viền trời/màu nâu của Skybox)")]
    [SerializeField] private bool overrideCameraBackgroundToVoid = true;

    [Tooltip("Màu nền hư vô khi nộ (Đen huyền bí hoặc xanh thẫm vũ trụ #02040A, triệt tiêu hoàn toàn màu nâu)")]
    [SerializeField] private Color voidBackgroundColor = new Color(0.01f, 0.015f, 0.03f, 1f);

    [Header("── 3. Ánh Sáng Môi Trường (Ambient Light) ───────────────────────")]
    [Tooltip("Triệt tiêu toàn bộ ánh sáng môi trường Ambient về đen tuyệt đối khi nộ (tránh dội màu nâu từ sàn/trời)")]
    [SerializeField] private bool blackOutAmbientLighting = true;

    [Tooltip("Cường độ Ambient Light khi bị làm tối (0 = tối đen hoàn toàn)")]
    [Range(0f, 1f)]
    [SerializeField] private float dimmedAmbientIntensity = 0f;

    [Header("── 4. Đèn Rọi Nhân Vật (Spotlight Caster) ──────────────────────")]
    [Tooltip("Đèn Spotlight chiếu từ trên xuống Caster (để trống script sẽ tự tạo tự động)")]
    [SerializeField] private Light casterSpotlight;

    [Tooltip("Độ cao của đèn rọi so với vị trí Tướng (mét)")]
    [SerializeField] private float spotlightHeight = 4.2f;

    [Tooltip("Khoảng lệch lùi về sau lưng Tướng để ánh sáng chiếu góc nghiêng ấn tượng (mét)")]
    [SerializeField] private float spotlightBackOffset = 0.8f;

    [Tooltip("Góc mở hình nón của đèn rọi (Spot Angle - độ)")]
    [SerializeField] private float spotlightAngle = 42f;

    [Tooltip("Cường độ đèn rọi khi sáng tối đa (URP khuyến nghị: 12 ~ 20)")]
    [SerializeField] private float spotlightIntensity = 80f;

    [Tooltip("Màu sắc đèn rọi (Mặc định: Trắng Bạc Ánh Trăng Tinh Khiết #EBF4FF - không bị ám nâu vàng)")]
    [SerializeField] private Color spotlightColor = new Color(0.92f, 0.96f, 1.0f, 1f);

    [Header("── 5. Vòng Tròn Sáng Dưới Sàn (Floor Glow Ring) ────────────────")]
    [Tooltip("Prefab vòng tròn ánh sáng / Decal hiển thị dưới chân Tướng (Tùy chọn)")]
    [SerializeField] private GameObject floorSpotlightRingPrefab;

    [Tooltip("Tự động tạo đĩa sáng ma pháp dưới chân Tướng nếu không gán Prefab")]
    [SerializeField] private bool autoGenerateFloorGlowDisk = true;

    [Tooltip("Texture vòng tròn ma pháp dưới sàn (Tự động tải 'Tex_SpotlightFloorRing' nếu để trống)")]
    [SerializeField] private Texture2D floorRingTexture;

    [Tooltip("Tốc độ xoay chậm của vòng tròn ma pháp dưới sàn (độ/giây, 0 = đứng yên)")]
    [SerializeField] private float floorRingRotationSpeed = 20f;

    [Tooltip("Bán kính vòng tròn sáng dưới chân (mét)")]
    [SerializeField] private float floorGlowRadius = 1.8f;

    [Header("── 6. Cận Cảnh Camera & Làm Chậm 2 Giây (Cinematic Close-Up) ──")]
    [Tooltip("Bật hiệu ứng phóng to cận cảnh Tướng và làm chậm thời gian khi nộ")]
    [SerializeField] private bool enableCinematicCloseUp = true;

    [Tooltip("Thời lượng làm chậm và cận cảnh (TÍNH THEO GIÂY THỰC TẾ / UNSCALED TIME, không bị ảnh hưởng bởi TimeScale)")]
    [SerializeField] private float closeUpDuration = 2.0f;

    [Tooltip("Tốc độ thời gian khi làm chậm thế giới 3D (0.15 = chậm 85%, tạo cảm giác kịch tính)")]
    [Range(0.01f, 1f)]
    [SerializeField] private float slowMotionTimeScale = 0.15f;

    [Tooltip("Khoảng cách từ Camera tới ngực/mặt Tướng khi cận cảnh (mét, tính dọc theo hướng nhìn của Camera ban đầu)")]
    [SerializeField] private float closeUpDistance = 3.2f;

    [Tooltip("Độ cao điểm ngắm trên thân Tướng (mét, mặc định 1.1m là ngang ngực/mặt)")]
    [SerializeField] private float closeUpTargetHeight = 1.1f;

    [Tooltip("Góc nhìn FOV của Camera khi cận cảnh (Gốc: 68 độ, cận cảnh hẹp: 40 độ tạo độ sâu trường ảnh và tập trung vào Tướng)")]
    [SerializeField] private float closeUpFov = 40f;

    [Tooltip("Thời gian trượt mượt mà của Camera khi Zoom In vào cận cảnh (giây thực tế)")]
    [SerializeField] private float cameraZoomInDuration = 0.25f;

    [Tooltip("Thời gian trượt mượt mà của Camera khi Zoom Out về góc cũ (giây thực tế)")]
    [SerializeField] private float cameraZoomOutDuration = 0.35f;

    [Header("── 7. Tốc Độ Chuyển Cảnh Ánh Sáng (Transition Timing) ──────────")]
    [Tooltip("Thời gian làm tối và bật đèn rọi (giây)")]
    [SerializeField] private float fadeInDuration = 0.2f;

    [Tooltip("Thời gian hoàn nguyên ánh sáng ban ngày (giây)")]
    [SerializeField] private float fadeOutDuration = 0.35f;

    // Static Events để các hệ thống UI (Cut-In Banner, Voice Line, VFX UI) lắng nghe:
    public static event Action<HeroCombatController, float> OnUltimateCinematicStarted;
    public static event Action OnUltimateCinematicEnded;

    // Runtime state
    private float originalDirLightIntensity = 1f;
    private Color originalDirLightColor = Color.white;
    private float originalAmbientIntensity = 1f;
    private Color originalAmbientSkyColor = Color.white;
    private Color originalAmbientEquatorColor = Color.white;
    private Color originalAmbientGroundColor = Color.white;
    private Color originalAmbientLightColor = Color.white;
    private UnityEngine.Rendering.AmbientMode originalAmbientMode = UnityEngine.Rendering.AmbientMode.Skybox;
    private float originalReflectionIntensity = 1f;

    private CameraClearFlags originalCameraClearFlags = CameraClearFlags.Skybox;
    private Color originalCameraBgColor = Color.black;
    private bool hasCachedCameraState = false;

    // Runtime camera state
    private Vector3 originalCameraPosition;
    private Quaternion originalCameraRotation;
    private float originalCameraFov = 68f;
    private bool hasCachedCameraTransform = false;
    private Coroutine cameraCinematicCoroutine;
    private bool isCinematicActive = false;

    private System.Collections.Generic.Dictionary<Light, float> cachedOtherLightIntensities = new System.Collections.Generic.Dictionary<Light, float>();

    private Coroutine transitionCoroutine;
    private bool isLightingDimmed = false;
    private GameObject floorRingInstance;
    private MeshRenderer proceduralFloorDiskRenderer;
    private Material proceduralFloorDiskMaterial;
    private HeroCombatController currentCaster;
    private bool isConnectedToBattleController = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        EnsureLights();
    }

    private void Start()
    {
        TryConnectToBattleController();
    }

    private void OnEnable()
    {
        TryConnectToBattleController();
    }

    private void OnDisable()
    {
        DisconnectFromBattleController();
        RestoreLightingImmediate();
    }

    private void OnDestroy()
    {
        DisconnectFromBattleController();
        if (proceduralFloorDiskMaterial != null)
        {
            Destroy(proceduralFloorDiskMaterial);
            proceduralFloorDiskMaterial = null;
        }
    }

    private void LateUpdate()
    {
        // Kiểm tra kết nối dự phòng nếu BattleController khởi tạo sau
        if (!isConnectedToBattleController)
        {
            TryConnectToBattleController();
        }

        // Bám sát theo vị trí của Caster trong toàn bộ chuỗi diễn hoạt (kể cả khi MoveUp lướt chém)
        UpdateSpotlightPosition();
    }

    /// <summary>
    /// Đăng ký lắng nghe sự kiện bắt đầu và kết thúc Tuyệt Kỹ từ CombatBattleController.
    /// </summary>
    public void TryConnectToBattleController()
    {
        if (isConnectedToBattleController) return;

        var battleController = CombatBattleController.Instance;
        if (battleController != null)
        {
            battleController.OnUltimateStarted += HandleUltimateStarted;
            battleController.OnUltimateEnded += HandleUltimateEnded;
            isConnectedToBattleController = true;
            Debug.Log("💡 [UltimateSpotlightView] Đã kết nối thành công với CombatBattleController!");
        }
    }

    private void DisconnectFromBattleController()
    {
        if (!isConnectedToBattleController) return;

        var battleController = CombatBattleController.Instance;
        if (battleController != null)
        {
            battleController.OnUltimateStarted -= HandleUltimateStarted;
            battleController.OnUltimateEnded -= HandleUltimateEnded;
        }
        isConnectedToBattleController = false;
    }

    /// <summary>
    /// Đảm bảo các thành phần đèn Directional, Spotlight và Vòng sáng sàn sẵn sàng.
    /// </summary>
    public void EnsureLights()
    {
        // 1. Tự động tìm Directional Light nếu chưa gán
        if (mainDirectionalLight == null)
        {
            var allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in allLights)
            {
                if (l != null && l.type == LightType.Directional && l.isActiveAndEnabled)
                {
                    mainDirectionalLight = l;
                    break;
                }
            }
        }

        // Chỉ cache giá trị gốc khi cảnh đang ở trạng thái bình thường (tránh cache nhầm giá trị đang tối)
        if (!isLightingDimmed && transitionCoroutine == null)
        {
            if (mainDirectionalLight != null)
            {
                originalDirLightIntensity = mainDirectionalLight.intensity;
                originalDirLightColor = mainDirectionalLight.color;
            }
            else
            {
                originalDirLightIntensity = 1f;
                originalDirLightColor = Color.white;
            }

            originalAmbientMode = RenderSettings.ambientMode;
            originalReflectionIntensity = RenderSettings.reflectionIntensity;
            originalAmbientIntensity = RenderSettings.ambientIntensity;
            originalAmbientSkyColor = RenderSettings.ambientSkyColor;
            originalAmbientEquatorColor = RenderSettings.ambientEquatorColor;
            originalAmbientGroundColor = RenderSettings.ambientGroundColor;
            originalAmbientLightColor = RenderSettings.ambientLight;
        }

        // Tự động tìm Main Camera nếu chưa gán
        if (targetCamera == null)
        {
            targetCamera = Camera.main ?? FindFirstObjectByType<Camera>();
        }

        if (targetCamera != null)
        {
            if (!hasCachedCameraState)
            {
                originalCameraClearFlags = targetCamera.clearFlags;
                originalCameraBgColor = targetCamera.backgroundColor;
                hasCachedCameraState = true;
            }

            if (!hasCachedCameraTransform && !isCinematicActive)
            {
                originalCameraPosition = targetCamera.transform.position;
                originalCameraRotation = targetCamera.transform.rotation;
                originalCameraFov = targetCamera.fieldOfView;
                hasCachedCameraTransform = true;
            }
        }

        // 2. Tự động khởi tạo Spotlight nếu chưa có
        if (casterSpotlight == null)
        {
            Transform existingSpot = transform.Find("Ultimate_CasterSpotlight");
            if (existingSpot != null)
            {
                casterSpotlight = existingSpot.GetComponent<Light>();
            }

            if (casterSpotlight == null)
            {
                GameObject spotObj = new GameObject("Ultimate_CasterSpotlight");
                spotObj.transform.SetParent(transform);
                casterSpotlight = spotObj.AddComponent<Light>();
                casterSpotlight.type = LightType.Spot;
                casterSpotlight.spotAngle = spotlightAngle;
                casterSpotlight.innerSpotAngle = spotlightAngle * 0.7f;
                casterSpotlight.color = spotlightColor;
                casterSpotlight.intensity = 0f;
                casterSpotlight.range = 25f;
                casterSpotlight.shadows = LightShadows.Soft;
                spotObj.SetActive(false);
            }
        }

        // 3. Khởi tạo vòng tròn ánh sáng dưới sàn
        EnsureFloorRing();
    }

    private void EnsureFloorRing()
    {
        if (floorSpotlightRingPrefab != null && floorRingInstance == null)
        {
            floorRingInstance = Instantiate(floorSpotlightRingPrefab, transform);
            floorRingInstance.name = "Ultimate_FloorRing";
            floorRingInstance.SetActive(false);
            return;
        }

        if (autoGenerateFloorGlowDisk && floorRingInstance == null)
        {
            GameObject diskObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            diskObj.name = "Ultimate_ProceduralFloorGlow";
            diskObj.transform.SetParent(transform);
            diskObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            diskObj.transform.localScale = new Vector3(floorGlowRadius * 2f, floorGlowRadius * 2f, 1f);

            var collider = diskObj.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            proceduralFloorDiskRenderer = diskObj.GetComponent<MeshRenderer>();
            Shader unlitTransparentShader = Shader.Find("Universal Render Pipeline/Unlit") 
                                         ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                         ?? Shader.Find("Sprites/Default") 
                                         ?? Shader.Find("UI/Default");

            if (unlitTransparentShader != null)
            {
                proceduralFloorDiskMaterial = new Material(unlitTransparentShader);
                Color ringCol = new Color(spotlightColor.r, spotlightColor.g, spotlightColor.b, 0.95f);
                if (proceduralFloorDiskMaterial.HasProperty("_BaseColor"))
                {
                    proceduralFloorDiskMaterial.SetColor("_BaseColor", ringCol);
                }
                else if (proceduralFloorDiskMaterial.HasProperty("_Color"))
                {
                    proceduralFloorDiskMaterial.SetColor("_Color", ringCol);
                }

                // Tự động lấy Texture ma pháp Tex_SpotlightFloorRing từ RAM (CombatResourceCache)
                if (floorRingTexture == null)
                {
                    floorRingTexture = CombatResourceCache.GetTexture("Tex_SpotlightFloorRing");
                }

                if (floorRingTexture != null)
                {
                    proceduralFloorDiskMaterial.mainTexture = floorRingTexture;
                    if (proceduralFloorDiskMaterial.HasProperty("_BaseMap"))
                    {
                        proceduralFloorDiskMaterial.SetTexture("_BaseMap", floorRingTexture);
                    }
                }

                proceduralFloorDiskRenderer.material = proceduralFloorDiskMaterial;
            }

            floorRingInstance = diskObj;
            floorRingInstance.SetActive(false);
        }
    }

    private void UpdateSpotlightPosition()
    {
        if (currentCaster == null || casterSpotlight == null)
        {
            return;
        }

        Vector3 casterPos = currentCaster.transform.position;
        Vector3 forwardDir = currentCaster.transform.forward;

        // Đặt đèn rọi ở trên cao, lệch lùi về sau lưng nhân vật một khoảng nhỏ để tạo góc chiếu xiên
        Vector3 spotPos = casterPos + Vector3.up * spotlightHeight - forwardDir * spotlightBackOffset;
        casterSpotlight.transform.position = spotPos;

        // Hướng chùm sáng rọi vào ngực/trung tâm nhân vật
        Vector3 aimTarget = casterPos + Vector3.up * 0.9f;
        casterSpotlight.transform.LookAt(aimTarget);

        // Vòng sáng nằm áp sát mặt sàn dưới chân Tướng và xoay chậm nhẹ nhàng
        if (floorRingInstance != null && floorRingInstance.activeInHierarchy)
        {
            floorRingInstance.transform.position = new Vector3(casterPos.x, casterPos.y + 0.03f, casterPos.z);
            if (floorRingRotationSpeed != 0f)
            {
                floorRingInstance.transform.Rotate(0f, 0f, floorRingRotationSpeed * Time.unscaledDeltaTime, Space.Self);
            }
        }
    }

    // ── GIAO DIỆN HIỂN THỊ CHÍNH (Public View API) ───────────────────────────

    /// <summary>
    /// Thực thi hiệu ứng thị giác: Làm tối không gian và rọi đèn vào Tướng đang thi triển Tuyệt Kỹ.
    /// </summary>
    /// <param name="caster">Tướng xuất chiêu.</param>
    public void PlayDimAndSpotlight(HeroCombatController caster)
    {
        if (caster == null) return;
        currentCaster = caster;

        EnsureLights();
        UpdateSpotlightPosition();

        if (enableCinematicCloseUp)
        {
            if (cameraCinematicCoroutine != null) StopCoroutine(cameraCinematicCoroutine);
            cameraCinematicCoroutine = StartCoroutine(CinematicCameraCloseUpRoutine(caster));
        }
        else
        {
            StartLightingTransition(true);
        }
    }

    /// <summary>
    /// Bắt đầu hiệu ứng chuyển cảnh ánh sáng (Làm tối hoặc Hoàn nguyên) theo thời gian tùy chỉnh.
    /// </summary>
    public void StartLightingTransition(bool isDimming, float? customDuration = null)
    {
        isLightingDimmed = isDimming;
        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = StartCoroutine(PerformTransitionRoutine(isDimming, customDuration));
    }

    /// <summary>
    /// Thực thi hiệu ứng thị giác: Hoàn nguyên ánh sáng bình thường của chiến trường.
    /// </summary>
    public void RestoreLighting()
    {
        if (!isLightingDimmed && transitionCoroutine == null) return;
        StartLightingTransition(false);
    }

    /// <summary>
    /// Hoàn nguyên ánh sáng ngay lập tức không qua hiệu ứng mờ dần (Dùng khi reset trận hoặc tắt component).
    /// </summary>
    public void RestoreLightingImmediate()
    {
        StopCinematicCameraImmediate();

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        if (mainDirectionalLight != null)
        {
            mainDirectionalLight.intensity = originalDirLightIntensity;
            mainDirectionalLight.color = originalDirLightColor;
        }

        RenderSettings.ambientMode = originalAmbientMode;
        RenderSettings.reflectionIntensity = originalReflectionIntensity;
        RenderSettings.ambientIntensity = originalAmbientIntensity;
        RenderSettings.ambientSkyColor = originalAmbientSkyColor;
        RenderSettings.ambientEquatorColor = originalAmbientEquatorColor;
        RenderSettings.ambientGroundColor = originalAmbientGroundColor;
        RenderSettings.ambientLight = originalAmbientLightColor;

        if (overrideCameraBackgroundToVoid && targetCamera != null && hasCachedCameraState)
        {
            targetCamera.clearFlags = originalCameraClearFlags;
            targetCamera.backgroundColor = originalCameraBgColor;
        }

        if (dimAllOtherLights && cachedOtherLightIntensities.Count > 0)
        {
            foreach (var kvp in cachedOtherLightIntensities)
            {
                if (kvp.Key != null) kvp.Key.intensity = kvp.Value;
            }
            cachedOtherLightIntensities.Clear();
        }

        if (casterSpotlight != null)
        {
            casterSpotlight.intensity = 0f;
            casterSpotlight.gameObject.SetActive(false);
        }

        if (floorRingInstance != null)
        {
            floorRingInstance.SetActive(false);
        }

        currentCaster = null;
    }

    private void HandleUltimateStarted(HeroCombatController caster)
    {
        PlayDimAndSpotlight(caster);
    }

    private void HandleUltimateEnded(HeroCombatController caster)
    {
        RestoreLighting();
    }

    private IEnumerator PerformTransitionRoutine(bool isDimming, float? customDuration = null)
    {
        float duration = customDuration ?? (isDimming ? fadeInDuration : fadeOutDuration);
        if (duration <= 0f) duration = 0.01f;
        float elapsed = 0f;

        if (isDimming)
        {
            casterSpotlight.gameObject.SetActive(true);
            if (floorRingInstance != null) floorRingInstance.SetActive(true);
            UpdateSpotlightPosition();

            // URP: ambient từ Skybox + reflection làm sàn vẫn sáng -> chuyển ambient sang Flat để tối thật sự
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = originalAmbientSkyColor;

            // Tắt/giảm tất cả các đèn phụ khác trong scene để không dội ánh sáng nâu
            if (dimAllOtherLights)
            {
                cachedOtherLightIntensities.Clear();
                var allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (var l in allLights)
                {
                    if (l != null && l != mainDirectionalLight && l != casterSpotlight && l.isActiveAndEnabled)
                    {
                        cachedOtherLightIntensities[l] = l.intensity;
                    }
                }
            }

            // Chuyển nền Camera sang Solid Color hư vô tối sâu (loại bỏ bầu trời / viền nâu của Skybox)
            if (overrideCameraBackgroundToVoid && targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
            }
        }

        float startDirIntensity = mainDirectionalLight != null ? mainDirectionalLight.intensity : originalDirLightIntensity;
        float targetDirIntensity = isDimming ? dimmedLightIntensity : originalDirLightIntensity;

        float startAmbient = RenderSettings.ambientIntensity;
        float targetAmbient = isDimming ? dimmedAmbientIntensity : originalAmbientIntensity;

        float startReflection = RenderSettings.reflectionIntensity;
        float targetReflection = isDimming ? 0f : originalReflectionIntensity;

        Color startSkyColor = RenderSettings.ambientSkyColor;
        Color targetSkyColor = isDimming && blackOutAmbientLighting ? Color.black : originalAmbientSkyColor;

        Color startEquatorColor = RenderSettings.ambientEquatorColor;
        Color targetEquatorColor = isDimming && blackOutAmbientLighting ? Color.black : originalAmbientEquatorColor;

        Color startGroundColor = RenderSettings.ambientGroundColor;
        Color targetGroundColor = isDimming && blackOutAmbientLighting ? Color.black : originalAmbientGroundColor;

        Color startAmbientLight = RenderSettings.ambientLight;
        Color targetAmbientLight = isDimming && blackOutAmbientLighting ? Color.black : originalAmbientSkyColor;

        Color startCamBg = targetCamera != null ? targetCamera.backgroundColor : originalCameraBgColor;
        Color targetCamBg = isDimming ? voidBackgroundColor : originalCameraBgColor;

        float startSpot = casterSpotlight.intensity;
        float targetSpot = isDimming ? spotlightIntensity : 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            // 1. Directional Light mặt trời
            if (mainDirectionalLight != null)
            {
                mainDirectionalLight.intensity = Mathf.Lerp(startDirIntensity, targetDirIntensity, smoothT);
            }

            // 2. Camera Background (Loại bỏ màu nâu của Skybox)
            if (overrideCameraBackgroundToVoid && targetCamera != null)
            {
                targetCamera.backgroundColor = Color.Lerp(startCamBg, targetCamBg, smoothT);
            }

            // 3. Ánh sáng môi trường Ambient (Triệt tiêu về đen)
            RenderSettings.ambientIntensity = Mathf.Lerp(startAmbient, targetAmbient, smoothT);
            RenderSettings.reflectionIntensity = Mathf.Lerp(startReflection, targetReflection, smoothT);
            if (blackOutAmbientLighting)
            {
                RenderSettings.ambientSkyColor = Color.Lerp(startSkyColor, targetSkyColor, smoothT);
                RenderSettings.ambientEquatorColor = Color.Lerp(startEquatorColor, targetEquatorColor, smoothT);
                RenderSettings.ambientGroundColor = Color.Lerp(startGroundColor, targetGroundColor, smoothT);
                RenderSettings.ambientLight = Color.Lerp(startAmbientLight, targetAmbientLight, smoothT);
            }

            // 4. Các đèn phụ khác trong Scene
            if (dimAllOtherLights && cachedOtherLightIntensities.Count > 0)
            {
                foreach (var kvp in cachedOtherLightIntensities)
                {
                    if (kvp.Key != null)
                    {
                        float startVal = isDimming ? kvp.Value : 0f;
                        float endVal = isDimming ? 0f : kvp.Value;
                        kvp.Key.intensity = Mathf.Lerp(startVal, endVal, smoothT);
                    }
                }
            }

            // 5. Spotlight rọi Caster
            casterSpotlight.intensity = Mathf.Lerp(startSpot, targetSpot, smoothT);

            yield return null;
        }

        // Đảm bảo gán chính xác giá trị đích cuối cùng
        if (mainDirectionalLight != null)
        {
            mainDirectionalLight.intensity = targetDirIntensity;
        }

        RenderSettings.ambientIntensity = targetAmbient;
        if (blackOutAmbientLighting)
        {
            RenderSettings.ambientSkyColor = targetSkyColor;
            RenderSettings.ambientEquatorColor = targetEquatorColor;
            RenderSettings.ambientGroundColor = targetGroundColor;
            RenderSettings.ambientLight = targetAmbientLight;
        }

        if (overrideCameraBackgroundToVoid && targetCamera != null)
        {
            targetCamera.backgroundColor = targetCamBg;
        }

        casterSpotlight.intensity = targetSpot;

        RenderSettings.reflectionIntensity = targetReflection;

        if (!isDimming)
        {
            // Hoàn nguyên hoàn toàn môi trường gốc (Skybox ambient)
            RenderSettings.ambientMode = originalAmbientMode;
            RenderSettings.ambientIntensity = originalAmbientIntensity;
            RenderSettings.ambientSkyColor = originalAmbientSkyColor;
            RenderSettings.ambientEquatorColor = originalAmbientEquatorColor;
            RenderSettings.ambientGroundColor = originalAmbientGroundColor;
            RenderSettings.ambientLight = originalAmbientLightColor;

            casterSpotlight.gameObject.SetActive(false);
            if (floorRingInstance != null) floorRingInstance.SetActive(false);

            if (overrideCameraBackgroundToVoid && targetCamera != null && hasCachedCameraState)
            {
                targetCamera.clearFlags = originalCameraClearFlags;
                targetCamera.backgroundColor = originalCameraBgColor;
            }

            if (dimAllOtherLights && cachedOtherLightIntensities.Count > 0)
            {
                foreach (var kvp in cachedOtherLightIntensities)
                {
                    if (kvp.Key != null) kvp.Key.intensity = kvp.Value;
                }
                cachedOtherLightIntensities.Clear();
            }

            currentCaster = null;
        }

        isLightingDimmed = isDimming;
        transitionCoroutine = null;
    }

    // ── DIỄN HOẠT CAMERA CẬN CẢNH & LÀM CHẬM 2 GIÂY ─────────────────────────

    private IEnumerator CinematicCameraCloseUpRoutine(HeroCombatController caster)
    {
        if (targetCamera == null || caster == null) yield break;

        isCinematicActive = true;

        // 1. Lưu lại Transform và FOV ban đầu của Camera nếu chưa lưu
        if (!hasCachedCameraTransform)
        {
            originalCameraPosition = targetCamera.transform.position;
            originalCameraRotation = targetCamera.transform.rotation;
            originalCameraFov = targetCamera.fieldOfView;
            hasCachedCameraTransform = true;
        }

        Vector3 startCamPos = targetCamera.transform.position;
        Quaternion startCamRot = targetCamera.transform.rotation;
        float startFov = targetCamera.fieldOfView;

        // Tính toán vị trí và góc nhìn cận cảnh đối với Tướng
        Vector3 targetCamPos = CalculateCloseUpCameraPosition(caster, out Quaternion targetCamRot);

        // Bắt đầu làm tối không gian và rọi Spotlight đồng bộ với thời gian Zoom In
        StartLightingTransition(true, cameraZoomInDuration);

        // 2. Zoom In mượt mà vào cận cảnh Tướng (DÙNG THỜI GIAN THỰC Time.unscaledDeltaTime)
        float zoomInTimer = 0f;
        while (zoomInTimer < cameraZoomInDuration)
        {
            zoomInTimer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(zoomInTimer / cameraZoomInDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            targetCamera.transform.position = Vector3.Lerp(startCamPos, targetCamPos, smoothT);
            targetCamera.transform.rotation = Quaternion.Slerp(startCamRot, targetCamRot, smoothT);
            targetCamera.fieldOfView = Mathf.Lerp(startFov, closeUpFov, smoothT);

            yield return null;
        }

        targetCamera.transform.position = targetCamPos;
        targetCamera.transform.rotation = targetCamRot;
        targetCamera.fieldOfView = closeUpFov;

        // 3. KÍCH HOẠT LÀM CHẬM THỜI GIAN (Slow Motion) cho thế giới 3D
        Time.timeScale = slowMotionTimeScale;

        // Bắn sự kiện cho các hệ thống UI (Cut-In Banner, Voice Line, VFX UI) biết
        OnUltimateCinematicStarted?.Invoke(caster, closeUpDuration);

        // 4. GIỮ CẬN CẢNH VÀ LÀM CHẬM ĐÚNG 2.0 GIÂY THỰC TẾ (Unscaled Time)
        // Trong suốt 2 giây này: Camera cận cảnh, không gian tối sâu, spotlight rọi sáng Tướng
        float holdTimer = 0f;
        Quaternion baseCamRot = hasCachedCameraTransform ? originalCameraRotation : (targetCamera != null ? targetCamera.transform.rotation : Quaternion.identity);
        Vector3 camRight = baseCamRot * Vector3.right;

        while (holdTimer < closeUpDuration)
        {
            holdTimer += Time.unscaledDeltaTime;
            float driftT = holdTimer / closeUpDuration;

            if (caster != null)
            {
                Vector3 currentCamPosDynamic = CalculateCloseUpCameraPosition(caster, out Quaternion currentLookRot);
                Vector3 drift = camRight * (0.06f * Mathf.Sin(driftT * Mathf.PI));
                targetCamera.transform.position = currentCamPosDynamic + drift;
                targetCamera.transform.rotation = currentLookRot;
            }

            yield return null;
        }

        // 5. Kết thúc 2 giây: Khôi phục lại TimeScale bình thường (tự động đúng theo 1x / 2x của người chơi)
        Time.timeScale = SpeedUpController.ResumeTimeScale;
        OnUltimateCinematicEnded?.Invoke();

        // 6. KHI BẮT ĐẦU ZOOM OUT: BẮT ĐẦU CHO KHUNG CẢNH VỀ BÌNH THƯỜNG!
        StartLightingTransition(false, cameraZoomOutDuration);

        // 7. Zoom Out mượt mà về lại góc nhìn toàn cảnh ban đầu (DÙNG Time.unscaledDeltaTime)
        Vector3 currentCamPos = targetCamera.transform.position;
        Quaternion currentCamRot = targetCamera.transform.rotation;
        float currentCamFov = targetCamera.fieldOfView;

        float zoomOutTimer = 0f;
        while (zoomOutTimer < cameraZoomOutDuration)
        {
            zoomOutTimer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(zoomOutTimer / cameraZoomOutDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            targetCamera.transform.position = Vector3.Lerp(currentCamPos, originalCameraPosition, smoothT);
            targetCamera.transform.rotation = Quaternion.Slerp(currentCamRot, originalCameraRotation, smoothT);
            targetCamera.fieldOfView = Mathf.Lerp(currentCamFov, originalCameraFov, smoothT);

            yield return null;
        }

        targetCamera.transform.position = originalCameraPosition;
        targetCamera.transform.rotation = originalCameraRotation;
        targetCamera.fieldOfView = originalCameraFov;

        isCinematicActive = false;
        cameraCinematicCoroutine = null;
    }

    private Vector3 CalculateCloseUpCameraPosition(HeroCombatController caster, out Quaternion lookRotation)
    {
        if (caster == null)
        {
            lookRotation = hasCachedCameraTransform ? originalCameraRotation : (targetCamera != null ? targetCamera.transform.rotation : Quaternion.identity);
            return hasCachedCameraTransform ? originalCameraPosition : (targetCamera != null ? targetCamera.transform.position : Vector3.zero);
        }

        Vector3 casterPos = caster.transform.position;
        Vector3 targetLookAt = casterPos + Vector3.up * closeUpTargetHeight;

        // Giữ nguyên góc nhìn (Rotation) của Camera ban đầu theo đúng yêu cầu
        Quaternion baseCamRot = hasCachedCameraTransform ? originalCameraRotation : (targetCamera != null ? targetCamera.transform.rotation : Quaternion.identity);
        Vector3 camForward = baseCamRot * Vector3.forward;

        // Đặt Camera lùi về phía sau theo đúng trục nhìn của Camera ban đầu một khoảng closeUpDistance
        // Giúp nhân vật được căn chính xác giữa màn hình từ góc nhìn quen thuộc của chiến trường
        Vector3 camPos = targetLookAt - camForward * closeUpDistance;
        lookRotation = baseCamRot;

        return camPos;
    }

    /// <summary>
    /// Dừng hiệu ứng camera và khôi phục timeScale ngay lập tức (dùng khi reset trận hoặc kết thúc sớm).
    /// </summary>
    public void StopCinematicCameraImmediate()
    {
        if (cameraCinematicCoroutine != null)
        {
            StopCoroutine(cameraCinematicCoroutine);
            cameraCinematicCoroutine = null;
        }

        // Khôi phục TimeScale bình thường
        Time.timeScale = SpeedUpController.ResumeTimeScale;

        // Khôi phục vị trí Camera
        if (targetCamera != null && hasCachedCameraTransform)
        {
            targetCamera.transform.position = originalCameraPosition;
            targetCamera.transform.rotation = originalCameraRotation;
            targetCamera.fieldOfView = originalCameraFov;
        }

        isCinematicActive = false;
    }

    // ── CÔNG CỤ TEST NHANH TRONG UNITY INSPECTOR ──────────────────────────────
    [ContextMenu("⚡ Test: Kích Hoạt Tối Không Gian + Đèn Rọi + Camera Cận Cảnh 2s")]
    private void TestDimAndSpotlight()
    {
        HeroCombatController testHero = null;
        if (CombatBattleController.Instance != null && CombatBattleController.Instance.Allies != null && CombatBattleController.Instance.Allies.Count > 0)
        {
            testHero = CombatBattleController.Instance.Allies[0];
        }
        if (testHero == null)
        {
            testHero = FindFirstObjectByType<HeroCombatController>();
        }

        if (testHero != null)
        {
            Debug.Log($"⚡ [UltimateSpotlightView] Bắt đầu test cận cảnh + rọi đèn vào 【{testHero.HeroName}】!");
            PlayDimAndSpotlight(testHero);
        }
        else
        {
            Debug.LogWarning("⚠️ Không tìm thấy HeroCombatController nào trên sân để test đèn rọi!");
        }
    }

    [ContextMenu("☀️ Test: Hoàn Nguyên Ánh Sáng & Camera")]
    private void TestRestoreLighting()
    {
        Debug.Log("☀️ [UltimateSpotlightView] Hoàn nguyên ánh sáng & Camera bình thường!");
        StopCinematicCameraImmediate();
        RestoreLighting();
    }
}
