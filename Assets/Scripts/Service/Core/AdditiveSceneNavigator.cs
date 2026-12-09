using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// [Manager / Service] Điều phối nạp sẵn (Preload) và đóng/mở tức thì (Show/Hide 0ms) các Scene phụ
/// (<c>SetupGrid</c>, <c>GachaScene</c>,...) theo chế độ Additive trên nền <c>LobbyScene</c>.
/// <para>
/// Kiến trúc Preload + Cache trong RAM:
/// 1. Trong lúc <c>LoadingScene</c> tải dữ liệu (hoặc ngay khi vào <c>LobbyScene</c>), nạp sẵn các Scene phụ
///    bằng <see cref="LoadSceneMode.Additive"/> rồi lập tức ẩn toàn bộ Root GameObjects đang hoạt động của chúng.
/// 2. Khi người chơi bấm mở <c>GachaScene</c> hoặc <c>SetupGrid</c>: ẩn <c>LobbyScene</c> và hiện Scene đích ngay lập tức (0ms).
/// 3. Khi người chơi bấm Back: ẩn Scene phụ (giữ nguyên trong RAM, không phải nạp lại lần sau) và hiện lại <c>LobbyScene</c> ngay lập tức (0ms).
/// </para>
/// </summary>
public class AdditiveSceneNavigator : MonoBehaviour
{
    private static AdditiveSceneNavigator instance;
    public static AdditiveSceneNavigator Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<AdditiveSceneNavigator>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[AdditiveSceneNavigator]");
                    instance = go.AddComponent<AdditiveSceneNavigator>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    public const string DEFAULT_HOST_SCENE = "LobbyScene";

    /// <summary>
    /// Danh sách các Scene phụ mặc định được nạp sẵn (Preload) và ẩn đi cùng với LobbyScene.
    /// </summary>
    public static readonly string[] DEFAULT_PRELOAD_SCENES = { "SetupGrid", "GachaScene" };

    /// <summary>
    /// Lưu danh sách các Root GameObjects đang active của từng Scene trước khi bị ẩn,
    /// đảm bảo khi bật lại chỉ bật đúng các object vốn đang active (không bật nhầm object ẩn sẵn trong thiết kế).
    /// </summary>
    private readonly Dictionary<string, List<GameObject>> hiddenRootsByScene =
        new Dictionary<string, List<GameObject>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Tập hợp các Scene đang trong quá trình nạp ngầm (Preload) cần được ẩn ngay lập tức trong HandleSceneLoaded.
    /// </summary>
    private readonly HashSet<string> preloadingScenes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Lưu các AudioListener và EventSystem của Scene đang hiển thị được tạm tắt trong tích tắc kích hoạt Scene Preload
    /// nhằm ngăn chặn triệt để cảnh báo "There are 2 audio listeners in the scene" và "Multiple EventSystems in scene".
    /// </summary>
    private readonly List<AudioListener> suppressedAudioListeners = new List<AudioListener>();
    private readonly List<EventSystem> suppressedEventSystems = new List<EventSystem>();
    private readonly List<Action> pendingPreloadCallbacks = new List<Action>();

    private string currentHostSceneName = DEFAULT_HOST_SCENE;
    private string currentSubSceneName = string.Empty;
    private string pendingActivationSceneName = string.Empty;
    private bool isTransitioning = false;
    private bool isPreloading = false;

    /// <summary>Scene phụ đang hiển thị hiện tại (rỗng nếu đang ở Lobby)</summary>
    public string CurrentSubSceneName => currentSubSceneName;

    /// <summary>Có đang trong quá trình chuyển cảnh hay không</summary>
    public bool IsTransitioning => isTransitioning;

    /// <summary>Có đang nạp sẵn (Preload) các Scene phụ trong nền hay không</summary>
    public bool IsPreloading => isPreloading;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    /// <summary>
    /// Được Unity gọi ngay sau khi Awake/OnEnable của Scene vừa nạp xong và TRƯỚC khi Start() chạy.
    /// - Nếu Scene thuộc diện Preload ngầm: lập tức ẩn toàn bộ Root GameObjects ngay trong cùng frame để không nháy hình/âm thanh.
    /// - Nếu Scene được mở trực tiếp: đặt làm ActiveScene để nhận đúng Skybox/Lighting.
    /// </summary>
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
        {
            // Khi chuyển cảnh bằng Single (VD: sang LoadingScene hoặc BattleScene),
            // toàn bộ Scene phụ Additive cũ đã được Unity tự giải phóng.
            hiddenRootsByScene.Clear();
            preloadingScenes.Clear();
            pendingPreloadCallbacks.Clear();
            currentSubSceneName = string.Empty;
            isPreloading = false;
            isTransitioning = false;
            return;
        }

        if (preloadingScenes.Contains(scene.name))
        {
            HideSceneRoots(scene);
            RestoreSuppressedAudioAndEventSystems();
            return;
        }

        if (!string.IsNullOrEmpty(pendingActivationSceneName) &&
            scene.name.Equals(pendingActivationSceneName, StringComparison.OrdinalIgnoreCase))
        {
            SceneManager.SetActiveScene(scene);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // 1. LUỒNG PRELOAD (NẠP SẴN VÀ ẨN SCENE KHI LOADING / VÀO LOBBY)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Nạp sẵn <c>LobbyScene</c> cùng các Scene phụ (<c>SetupGrid</c>, <c>GachaScene</c>) vào RAM và ẩn toàn bộ đi
    /// trong lúc màn hình <c>LoadingScene</c> vẫn đang hiển thị thanh tiến trình.
    /// </summary>
    public IEnumerator PreloadLobbyAndSubScenesHiddenRoutine(
        string hostSceneName = DEFAULT_HOST_SCENE,
        string[] subSceneNames = null,
        Action<float, string> onProgress = null)
    {
        string[] targets = subSceneNames ?? DEFAULT_PRELOAD_SCENES;
        currentHostSceneName = hostSceneName;
        isPreloading = true;

        List<string> scenesToPreload = new List<string> { hostSceneName };
        for (int i = 0; i < targets.Length; i++)
        {
            if (!string.IsNullOrEmpty(targets[i]) &&
                !scenesToPreload.Contains(targets[i]))
            {
                scenesToPreload.Add(targets[i]);
            }
        }

        int totalSteps = scenesToPreload.Count;
        for (int i = 0; i < totalSteps; i++)
        {
            string sceneName = scenesToPreload[i];
            Scene scene = SceneManager.GetSceneByName(sceneName);

            if (!scene.isLoaded)
            {
                yield return PreloadSingleSceneSilentlyRoutine(
                    sceneName,
                    p =>
                    {
                        float totalProg = (i + p) / totalSteps;
                        onProgress?.Invoke(totalProg, "Đang tải tài nguyên...");
                    }
                );
            }
            else
            {
                HideSceneRoots(scene);
            }
        }

        isPreloading = false;
        onProgress?.Invoke(1f, "Đang tải tài nguyên...");
        FlushPendingPreloadCallbacks();
    }

    /// <summary>
    /// Sau khi thanh Loading đạt 100%: ẩn và gỡ <c>LoadingScene</c>, đồng thời bật <c>LobbyScene</c> đã nạp sẵn lên ngay lập tức (0ms).
    /// Các Scene phụ (<c>SetupGrid</c>, <c>GachaScene</c>) tiếp tục nằm chờ sẵn (ẩn) trong RAM.
    /// </summary>
    public void ActivatePreloadedHostFromLoading(Scene loadingScene, string hostSceneName = DEFAULT_HOST_SCENE)
    {
        StartCoroutine(ActivatePreloadedHostFromLoadingRoutine(loadingScene, hostSceneName));
    }

    private IEnumerator ActivatePreloadedHostFromLoadingRoutine(Scene loadingScene, string hostSceneName)
    {
        currentHostSceneName = hostSceneName;
        currentSubSceneName = string.Empty;

        Scene hostScene = SceneManager.GetSceneByName(hostSceneName);
        if (!hostScene.isLoaded)
        {
            // Fallback nếu hostScene chưa kịp preload
            SceneManager.LoadScene(hostSceneName);
            yield break;
        }

        // 1. Ẩn LoadingScene ngay lập tức
        if (loadingScene.isLoaded && !loadingScene.name.Equals(hostSceneName, StringComparison.OrdinalIgnoreCase))
        {
            HideSceneRoots(loadingScene);
        }

        // 2. Bật LobbyScene ngay lập tức (0ms) và đặt làm ActiveScene
        ShowSceneRoots(hostScene);
        SceneManager.SetActiveScene(hostScene);

        // 3. Giải phóng LoadingScene khỏi bộ nhớ
        if (loadingScene.isLoaded && !loadingScene.name.Equals(hostSceneName, StringComparison.OrdinalIgnoreCase))
        {
            hiddenRootsByScene.Remove(loadingScene.name);
            yield return SceneManager.UnloadSceneAsync(loadingScene);
        }

        Debug.Log($"✅ [AdditiveSceneNavigator] Đã mở '{hostSceneName}' tức thì (Các Scene phụ [{string.Join(", ", DEFAULT_PRELOAD_SCENES)}] đang chờ sẵn trong RAM).");
    }

    /// <summary>
    /// Đảm bảo các Scene phụ (<c>SetupGrid</c>, <c>GachaScene</c>) đã được nạp sẵn và ẩn trong RAM.
    /// Tự động chạy ngầm nếu mở trực tiếp <c>LobbyScene</c> từ Unity Editor mà không đi qua <c>LoadingScene</c>.
    /// </summary>
    public void EnsureSubScenesPreloaded(string hostSceneName = DEFAULT_HOST_SCENE, string[] subSceneNames = null, Action onCompleted = null)
    {
        string[] targets = subSceneNames ?? DEFAULT_PRELOAD_SCENES;
        currentHostSceneName = hostSceneName;

        bool needsPreload = false;
        for (int i = 0; i < targets.Length; i++)
        {
            if (!string.IsNullOrEmpty(targets[i]) && !SceneManager.GetSceneByName(targets[i]).isLoaded)
            {
                needsPreload = true;
                break;
            }
        }

        if (!needsPreload)
        {
            if (!isPreloading)
            {
                onCompleted?.Invoke();
            }
            else if (onCompleted != null)
            {
                pendingPreloadCallbacks.Add(onCompleted);
            }
            return;
        }

        if (onCompleted != null)
        {
            pendingPreloadCallbacks.Add(onCompleted);
        }

        if (!isPreloading)
        {
            StartCoroutine(PreloadSubScenesBackgroundRoutine(hostSceneName, targets));
        }
    }

    private IEnumerator PreloadSubScenesBackgroundRoutine(string hostSceneName, string[] targets)
    {
        isPreloading = true;

        for (int i = 0; i < targets.Length; i++)
        {
            string subName = targets[i];
            if (string.IsNullOrEmpty(subName)) continue;

            // Nếu người chơi đã chủ động bấm mở Scene này trong lúc đang chờ preload thì bỏ qua không ẩn nó
            if (subName.Equals(currentSubSceneName, StringComparison.OrdinalIgnoreCase))
                continue;

            Scene subScene = SceneManager.GetSceneByName(subName);
            if (!subScene.isLoaded)
            {
                yield return PreloadSingleSceneSilentlyRoutine(subName, null);
            }
        }

        // Đảm bảo ActiveScene vẫn giữ đúng ở Scene hiện tại đang hiển thị
        string activeTarget = !string.IsNullOrEmpty(currentSubSceneName) ? currentSubSceneName : hostSceneName;
        Scene activeScene = SceneManager.GetSceneByName(activeTarget);
        if (activeScene.isLoaded)
        {
            SceneManager.SetActiveScene(activeScene);
        }

        isPreloading = false;
        Debug.Log($"✅ [AdditiveSceneNavigator] Đã Preload ngầm hoàn tất: [{string.Join(", ", targets)}].");
        FlushPendingPreloadCallbacks();
    }

    private void FlushPendingPreloadCallbacks()
    {
        if (pendingPreloadCallbacks.Count == 0) return;

        var callbacks = new List<Action>(pendingPreloadCallbacks);
        pendingPreloadCallbacks.Clear();
        for (int i = 0; i < callbacks.Count; i++)
        {
            try
            {
                callbacks[i]?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // 2. MỞ SCENE PHỤ (ẨN SCENE HIỆN TẠI -> HIỆN SCENE ĐÍCH TỨC THÌ)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Mở Scene phụ (<c>GachaScene</c> hoặc <c>SetupGrid</c>).
    /// Nếu Scene đã được Preload trong RAM: ẩn <c>LobbyScene</c> và bật Scene đích ngay lập tức (0ms).
    /// </summary>
    public void OpenSubScene(string subSceneName, string hostSceneName = DEFAULT_HOST_SCENE, Action onOpened = null)
    {
        if (string.IsNullOrEmpty(subSceneName)) return;

        if (isTransitioning)
        {
            Debug.LogWarning($"[AdditiveSceneNavigator] Đang chuyển cảnh, bỏ qua yêu cầu mở '{subSceneName}'.");
            return;
        }

        if (!string.IsNullOrEmpty(hostSceneName))
        {
            currentHostSceneName = hostSceneName;
        }

        // Trường hợp 1: Scene đích ĐÃ NẠP SẴN trong RAM (Preloaded) -> Chuyển đổi Ẩn/Hiện tức thì (0ms)!
        Scene existingSub = SceneManager.GetSceneByName(subSceneName);
        if (existingSub.isLoaded && !preloadingScenes.Contains(subSceneName))
        {
            ActivatePreloadedSubSceneInstant(existingSub, currentHostSceneName);
            onOpened?.Invoke();
            return;
        }

        // Trường hợp 2: Scene đang được nạp dở hoặc chưa nạp -> Chờ nạp xong rồi bật lên
        StartCoroutine(OpenSubSceneFallbackRoutine(subSceneName, currentHostSceneName, onOpened));
    }

    private void ActivatePreloadedSubSceneInstant(Scene targetSubScene, string hostSceneName)
    {
        // 1. Nếu đang mở một Scene phụ khác thì ẩn Scene phụ đó đi (giữ lại trong RAM)
        if (!string.IsNullOrEmpty(currentSubSceneName) &&
            !currentSubSceneName.Equals(targetSubScene.name, StringComparison.OrdinalIgnoreCase))
        {
            Scene prevSub = SceneManager.GetSceneByName(currentSubSceneName);
            if (prevSub.isLoaded)
            {
                HideSceneRoots(prevSub);
            }
        }

        // 2. Ẩn Host Scene (LobbyScene)
        Scene hostScene = SceneManager.GetSceneByName(hostSceneName);
        if (hostScene.isLoaded)
        {
            HideSceneRoots(hostScene);
        }

        // 3. Hiện Scene phụ đích và chuyển ActiveScene sang đó (để ăn đúng Skybox, Lighting và Instantiate)
        ShowSceneRoots(targetSubScene);
        SceneManager.SetActiveScene(targetSubScene);
        currentSubSceneName = targetSubScene.name;

        Debug.Log($"⚡ [AdditiveSceneNavigator] Hiển thị tức thì (0ms) Scene '{targetSubScene.name}' (Đã ẩn '{hostSceneName}').");
    }

    private IEnumerator OpenSubSceneFallbackRoutine(string subSceneName, string hostSceneName, Action onOpened)
    {
        isTransitioning = true;

        // Nếu Scene này đang nằm trong hàng đợi Preload ngầm thì chờ nó nạp xong
        while (preloadingScenes.Contains(subSceneName))
        {
            yield return null;
        }

        Scene targetSub = SceneManager.GetSceneByName(subSceneName);
        if (targetSub.isLoaded)
        {
            isTransitioning = false;
            ActivatePreloadedSubSceneInstant(targetSub, hostSceneName);
            onOpened?.Invoke();
            yield break;
        }

        // Nếu chưa được nạp thì nạp Additive ngay bây giờ
        Scene hostScene = SceneManager.GetSceneByName(hostSceneName);
        if (!hostScene.isLoaded)
        {
            hostScene = SceneManager.GetActiveScene();
            currentHostSceneName = hostScene.name;
        }

        if (!string.IsNullOrEmpty(currentSubSceneName) &&
            !currentSubSceneName.Equals(subSceneName, StringComparison.OrdinalIgnoreCase))
        {
            Scene prevSub = SceneManager.GetSceneByName(currentSubSceneName);
            if (prevSub.isLoaded)
            {
                HideSceneRoots(prevSub);
            }
        }

        pendingActivationSceneName = subSceneName;
        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(subSceneName, LoadSceneMode.Additive);
        if (asyncLoad == null)
        {
            Debug.LogError($"❌ [AdditiveSceneNavigator] Không thể nạp Scene '{subSceneName}'. Hãy kiểm tra Build Settings!");
            pendingActivationSceneName = string.Empty;
            isTransitioning = false;
            yield break;
        }

        asyncLoad.allowSceneActivation = false;
        while (asyncLoad.progress < 0.9f)
        {
            yield return null;
        }

        HideSceneRoots(hostScene);

        asyncLoad.allowSceneActivation = true;
        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        targetSub = SceneManager.GetSceneByName(subSceneName);
        if (targetSub.isLoaded)
        {
            ShowSceneRoots(targetSub);
            SceneManager.SetActiveScene(targetSub);
            currentSubSceneName = targetSub.name;
        }

        pendingActivationSceneName = string.Empty;
        isTransitioning = false;

        Debug.Log($"✅ [AdditiveSceneNavigator] Đã nạp và mở Scene '{subSceneName}' (Đã ẩn '{currentHostSceneName}').");
        onOpened?.Invoke();
    }

    // ══════════════════════════════════════════════════════════════════════════
    // 3. ĐÓNG SCENE PHỤ (ẨN SCENE PHỤ GIỮ TRONG RAM -> HIỆN LẠI LOBBY TỨC THÌ)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Ẩn Scene phụ hiện tại (giữ nguyên trong RAM để lần sau mở lại tốn 0ms) và hiển thị lại <c>LobbyScene</c> tức thì.
    /// Nếu chạy thử trực tiếp Scene phụ trong Editor (chưa có <c>LobbyScene</c>), sẽ fallback về <c>LoadScene</c>.
    /// </summary>
    public void CloseSubScene(string subSceneName = null, string fallbackHostSceneName = DEFAULT_HOST_SCENE, Action onClosed = null)
    {
        if (isTransitioning) return;

        string targetSubName = !string.IsNullOrEmpty(subSceneName) ? subSceneName : currentSubSceneName;
        string targetHostName = !string.IsNullOrEmpty(currentHostSceneName) ? currentHostSceneName : fallbackHostSceneName;

        Scene hostScene = SceneManager.GetSceneByName(targetHostName);

        // Trường hợp test trực tiếp SetupGrid hoặc GachaScene trong Editor (LobbyScene chưa từng được nạp)
        if (!hostScene.isLoaded)
        {
            Debug.Log($"[AdditiveSceneNavigator] Host Scene '{targetHostName}' chưa có trong RAM, chuyển cảnh thông thường...");
            currentSubSceneName = string.Empty;
            hiddenRootsByScene.Clear();
            SceneManager.LoadScene(fallbackHostSceneName);
            onClosed?.Invoke();
            return;
        }

        // 1. Ẩn Scene phụ (KHÔNG Unload để giữ cache trong RAM cho lần mở tiếp theo)
        if (!string.IsNullOrEmpty(targetSubName))
        {
            Scene subScene = SceneManager.GetSceneByName(targetSubName);
            if (subScene.isLoaded)
            {
                HideSceneRoots(subScene);
            }
        }

        // 2. Hiện lại LobbyScene ngay lập tức (0ms) và đặt làm ActiveScene
        ShowSceneRoots(hostScene);
        SceneManager.SetActiveScene(hostScene);
        currentSubSceneName = string.Empty;

        Debug.Log($"⚡ [AdditiveSceneNavigator] Đã ẩn '{targetSubName}' (giữ trong RAM) và mở lại '{hostScene.name}' tức thì (0ms).");
        onClosed?.Invoke();
    }

    /// <summary>
    /// Đóng (ẩn) Scene phụ đang hiển thị hiện tại và quay về LobbyScene.
    /// </summary>
    public void CloseCurrentSubScene(Action onClosed = null)
    {
        CloseSubScene(currentSubSceneName, DEFAULT_HOST_SCENE, onClosed);
    }

    // ══════════════════════════════════════════════════════════════════════════
    // 4. QUẢN LÝ ẨN / HIỆN ROOT GAMEOBJECTS & CHỐNG XUNG ĐỘT KHI PRELOAD
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Nạp ngầm 1 Scene theo cơ chế:
    /// 1. Nạp tới 90% với <c>allowSceneActivation = false</c> (chưa chạy Awake/OnEnable).
    /// 2. Ngay trước khi cho phép kích hoạt (<c>allowSceneActivation = true</c>), tạm tắt AudioListener &amp; EventSystem
    ///    đang bật ở Scene hiện tại để trong tích tắc Unity gọi <c>OnEnable()</c> của Scene mới KHÔNG bao giờ xảy ra
    ///    tình trạng có 2 AudioListener hoặc 2 EventSystem cùng bật.
    /// 3. Ngay trong <see cref="HandleSceneLoaded"/> (cùng 1 tick với bước 2), ẩn toàn bộ Root của Scene mới và bật trả lại
    ///    AudioListener &amp; EventSystem của Scene hiện tại.
    /// </summary>
    private IEnumerator PreloadSingleSceneSilentlyRoutine(string sceneName, Action<float> onProgress)
    {
        preloadingScenes.Add(sceneName);

        AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        if (loadOp == null)
        {
            Debug.LogWarning($"[AdditiveSceneNavigator] Không thể preload Scene '{sceneName}'. Hãy kiểm tra Build Settings!");
            preloadingScenes.Remove(sceneName);
            yield break;
        }

        loadOp.allowSceneActivation = false;
        while (loadOp.progress < 0.9f)
        {
            onProgress?.Invoke(loadOp.progress);
            yield return null;
        }

        onProgress?.Invoke(0.95f);

        // Tạm tắt AudioListener & EventSystem của Scene đang hiển thị trước tích tắc kích hoạt Scene Preload
        SuppressCurrentAudioAndEventSystems();

        loadOp.allowSceneActivation = true;
        while (!loadOp.isDone)
        {
            yield return null;
        }

        // Đảm bảo khôi phục nếu chưa được gọi trong HandleSceneLoaded
        RestoreSuppressedAudioAndEventSystems();
        preloadingScenes.Remove(sceneName);
        onProgress?.Invoke(1f);
    }

    private void SuppressCurrentAudioAndEventSystems()
    {
        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] != null && listeners[i].enabled)
            {
                listeners[i].enabled = false;
                if (!suppressedAudioListeners.Contains(listeners[i]))
                {
                    suppressedAudioListeners.Add(listeners[i]);
                }
            }
        }

        EventSystem[] eventSystems = FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
        for (int i = 0; i < eventSystems.Length; i++)
        {
            if (eventSystems[i] != null && eventSystems[i].enabled)
            {
                eventSystems[i].enabled = false;
                if (!suppressedEventSystems.Contains(eventSystems[i]))
                {
                    suppressedEventSystems.Add(eventSystems[i]);
                }
            }
        }
    }

    private void RestoreSuppressedAudioAndEventSystems()
    {
        for (int i = 0; i < suppressedAudioListeners.Count; i++)
        {
            if (suppressedAudioListeners[i] != null)
            {
                suppressedAudioListeners[i].enabled = true;
            }
        }
        suppressedAudioListeners.Clear();

        for (int i = 0; i < suppressedEventSystems.Count; i++)
        {
            if (suppressedEventSystems[i] != null)
            {
                suppressedEventSystems[i].enabled = true;
            }
        }
        suppressedEventSystems.Clear();
    }

    private void HideSceneRoots(Scene scene)
    {
        if (!scene.isLoaded) return;

        if (!hiddenRootsByScene.TryGetValue(scene.name, out List<GameObject> hiddenList))
        {
            hiddenList = new List<GameObject>();
            hiddenRootsByScene[scene.name] = hiddenList;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject rootObj = roots[i];
            if (rootObj != null && rootObj.activeSelf)
            {
                if (!hiddenList.Contains(rootObj))
                {
                    hiddenList.Add(rootObj);
                }
                rootObj.SetActive(false);
            }
        }
    }

    private void ShowSceneRoots(Scene scene)
    {
        if (!scene.isLoaded) return;

        if (hiddenRootsByScene.TryGetValue(scene.name, out List<GameObject> hiddenList) && hiddenList.Count > 0)
        {
            for (int i = 0; i < hiddenList.Count; i++)
            {
                GameObject rootObj = hiddenList[i];
                if (rootObj != null)
                {
                    rootObj.SetActive(true);
                }
            }
            hiddenList.Clear();
        }
    }
}
