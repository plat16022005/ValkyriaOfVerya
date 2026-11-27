using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Controller] Điều phối màn hình chuyển cảnh LoadingScene.
/// Tuân thủ nghiêm ngặt MVC:
/// 1. Controller GỌI SERVICE (PlayerLoadingFlowService) để thực thi logic tải dữ liệu.
/// 2. Controller GỌI VIEW (LoadingSceneView) để đưa dữ liệu tiến trình ra màn hình.
/// 3. Khi hoàn tất, điều phối chuyển cảnh vào LobbyScene.
/// </summary>
public class LoadingSceneController : MonoBehaviour
{
    [Header("── MVC View Reference ──────────────────────")]
    [SerializeField] private LoadingSceneView view;

    [Header("── Scene Navigation ────────────────────────")]
    [SerializeField] private string targetSceneName = "LobbyScene";
    [Tooltip("Danh sách các Scene phụ được nạp sẵn (Preload) và ẩn đi ngay trong lúc Loading")]
    [SerializeField] private string[] preloadSubScenes = { "SetupGrid", "GachaScene" };

    private void Awake()
    {
        if (view == null)
        {
            view = FindAnyObjectByType<LoadingSceneView>();
            if (view == null)
            {
                view = gameObject.AddComponent<LoadingSceneView>();
            }
        }
    }

    private void Start()
    {
        // ── CHẾ ĐỘ 1: NẠP TRẬN ĐẤU (VFX, HERO, ANIMATION, RESOURCES VÀO RAM TRƯỚC KHI VÀO BATTLE SCENE) ──
        if (BattleLoadingPreloadService.Instance.IsPendingBattleLoad)
        {
            StartCoroutine(ExecuteBattleLoadingFlowCoroutine());
            return;
        }

        // ── CHẾ ĐỘ 2: ĐĂNG NHẬP VÀO SẢNH CHÍNH (LOGIN -> LOBBY SCENE) ──
        // 1. Controller gọi View đưa thông báo khởi đầu ra màn hình
        view.UpdateProgress(0.05f, "Đang tải...");

        // 2. Controller GỌI SERVICE để thực thi logic tải dữ liệu (chiếm 0% -> 75% thanh tiến trình)
        PlayerLoadingFlowService.Instance.StartLoadingFlow(
            onProgress: (prog, msg) =>
            {
                // Nhận phản hồi từ Service -> GỌI VIEW hiển thị ra màn hình
                view.UpdateProgress(Mathf.Clamp01(prog) * 0.75f, msg);
            },
            onSuccess: () =>
            {
                StartCoroutine(CompleteAndTransitionCoroutine());
            },
            onFailure: errorMsg =>
            {
                view.ShowError($"Lỗi tải dữ liệu: {errorMsg}");
                Debug.LogError($"[LoadingSceneController] {errorMsg}");
            }
        );
    }

    private IEnumerator ExecuteBattleLoadingFlowCoroutine()
    {
        view.UpdateProgress(0.05f, "Đang tải...");

        yield return BattleLoadingPreloadService.Instance.ExecuteBattlePreloadRoutine(
            loadingScene: gameObject.scene,
            onProgress: (prog, msg) =>
            {
                view.UpdateProgress(prog, msg);
            },
            onComplete: () =>
            {
                view.ShowComplete("Hoàn tất! (100%)");
            }
        );

        while (!view.IsAnimationComplete)
        {
            yield return null;
        }

        yield return new WaitForSeconds(0.25f);

        yield return BattleLoadingPreloadService.Instance.FinalizeLoadingAndStartBattleRoutine(gameObject.scene);
    }

    private IEnumerator CompleteAndTransitionCoroutine()
    {
        // 3. Nạp sẵn các Scene cần thiết vào RAM và ẩn đi (75% -> 98%)
        yield return AdditiveSceneNavigator.Instance.PreloadLobbyAndSubScenesHiddenRoutine(
            hostSceneName: targetSceneName,
            subSceneNames: preloadSubScenes,
            onProgress: (preloadProg, preloadMsg) =>
            {
                view.UpdateProgress(0.75f + Mathf.Clamp01(preloadProg) * 0.23f, preloadMsg);
            }
        );

        // 4. Gọi View hiển thị thông báo hoàn thành 100%
        view.ShowComplete("Hoàn tất! (100%)");

        // Chờ hiệu ứng thị giác của View chạy mượt tới 100%
        while (!view.IsAnimationComplete)
        {
            yield return null;
        }

        yield return new WaitForSeconds(0.4f);

        Debug.Log($"[LoadingSceneController] Kích hoạt tức thì {targetSceneName} (các Scene phụ đã sẵn sàng trong RAM)...");
        AdditiveSceneNavigator.Instance.ActivatePreloadedHostFromLoading(gameObject.scene, targetSceneName);
    }
}
