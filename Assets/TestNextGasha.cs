using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Controller] Điều khiển phòng Gacha 3D (GachaScene) và điều hướng quay lại LobbyScene (hỗ trợ Additive Scene).
/// </summary>
public class TestNextGasha : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Button backButton;
    [SerializeField] private string lobbySceneName = AdditiveSceneNavigator.DEFAULT_HOST_SCENE;

    private void Awake()
    {
        AutoBindCameraAnimator();
        AutoBindBackButton();
        AutoSetupGachaUi();
    }

    private void AutoSetupGachaUi()
    {
        var roots = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].GetComponentInChildren<GachaSceneController>(true) != null)
            {
                return;
            }
        }

        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null) continue;
            var canvas = roots[i].GetComponentInChildren<Canvas>(true);
            if (canvas != null)
            {
                if (canvas.GetComponent<GachaSceneView>() == null)
                {
                    canvas.gameObject.AddComponent<GachaSceneView>();
                }
                if (canvas.GetComponent<GachaSceneController>() == null)
                {
                    canvas.gameObject.AddComponent<GachaSceneController>();
                }
                return;
            }
        }
    }

    private void Start()
    {
        AutoBindCameraAnimator();
    }

    private void AutoBindCameraAnimator()
    {
        if (animator != null) return;

        var roots = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            var cam = roots[i].GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                animator = cam.GetComponent<Animator>();
                if (animator != null) return;
            }
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            animator = mainCam.GetComponent<Animator>();
        }
    }

    private void AutoBindBackButton()
    {
        if (backButton == null)
        {
            var canvases = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < canvases.Length; i++)
            {
                var canvas = canvases[i].GetComponentInChildren<Canvas>(true);
                if (canvas != null)
                {
                    var buttons = canvas.GetComponentsInChildren<Button>(true);
                    foreach (var btn in buttons)
                    {
                        if (btn != null &&
                            (btn.gameObject.name.Contains("Back", System.StringComparison.OrdinalIgnoreCase) ||
                             btn.gameObject.name.Equals("Button", System.StringComparison.OrdinalIgnoreCase) ||
                             btn.gameObject.name.Equals("OffPanel", System.StringComparison.OrdinalIgnoreCase)))
                        {
                            backButton = btn;
                            break;
                        }
                    }
                    if (backButton != null) break;
                }
            }
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(BackToLobby);
            backButton.onClick.AddListener(BackToLobby);
        }
    }

    private void Update()
    {
        if (IsKeyPressed(KeyCode.N))
        {
            StartCoroutine(NextGashaponNormal());
        }
        else if (IsKeyPressed(KeyCode.M))
        {
            StartCoroutine(NextGashaponSpecial());
        }
        else if (IsKeyPressed(KeyCode.Escape))
        {
            BackToLobby();
        }
    }

    private bool IsKeyPressed(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (key == KeyCode.N && kb.nKey.wasPressedThisFrame) return true;
            if (key == KeyCode.M && kb.mKey.wasPressedThisFrame) return true;
            if (key == KeyCode.Escape && kb.escapeKey.wasPressedThisFrame) return true;
        }
#endif
        return Input.GetKeyDown(key);
    }

    public IEnumerator NextGashaponNormal()
    {
        if (animator == null) yield break;
        animator.SetTrigger("NextGashaponNormal");
        yield return new WaitForSeconds(0.5f);
        animator.SetFloat("Gashapon", 1f);
    }

    public IEnumerator NextGashaponSpecial()
    {
        if (animator == null) yield break;
        animator.SetTrigger("NextGashaponSpecial");
        yield return new WaitForSeconds(0.5f);
        animator.SetFloat("Gashapon", 0f);
    }

    /// <summary>
    /// Đóng GachaScene (Unload Additive) và khôi phục ngay lập tức LobbyScene.
    /// </summary>
    public void BackToLobby()
    {
        string targetLobby = !string.IsNullOrEmpty(lobbySceneName) ? lobbySceneName : AdditiveSceneNavigator.DEFAULT_HOST_SCENE;
        AdditiveSceneNavigator.Instance.CloseSubScene(gameObject.scene.name, targetLobby);
    }
}
