using System.Collections;
using UnityEngine;

/// <summary>
/// [View / VFX] Quản lý phát hiệu ứng hồi máu (Heal VFX) cho nhân vật:
/// - Lắng nghe sự kiện <see cref="HeroCombatController.OnHealed"/>.
/// - Sinh hiệu ứng hồi máu tại gốc chân (RootSocket / RootPosition) của nhân vật.
/// - Tự động xóa (Destroy) sau đúng 2 giây (hoặc thời gian tùy chỉnh).
/// - Hỗ trợ nạp Prefab tự động từ Resources hoặc gán thủ công qua Inspector.
/// </summary>
[RequireComponent(typeof(HeroCombatController))]
public class HeroHealReactionView : MonoBehaviour
{
    [Header("── 1. Cấu Hình Prefab VFX Hồi Máu ────────────────────")]
    [Tooltip("Prefab VFX hồi máu (Ground Ring + Rising Sparkles/Crosses + Ambient Aura).\nNếu để trống, tự động nạp từ Resources 'VFX/VFX_Heal_Aura' hoặc 'VFX_Heal_Aura'.")]
    [SerializeField] private GameObject healVfxPrefab;

    [Tooltip("Thời gian tồn tại của VFX trước khi tự động xóa (mặc định 2 giây)")]
    [SerializeField] private float vfxLifetime = 2.0f;

    [Tooltip("Gắn VFX làm con của nhân vật để hiệu ứng di chuyển theo nhân vật")]
    [SerializeField] private bool followCharacter = true;

    [Tooltip("Khoảng cách thời gian giữa các hiệu ứng đầu lượt (giây). Nên bằng giá trị bên HeroDamageTextView")]
    [SerializeField] private float effectGapSeconds = 0.8f;

    [Tooltip("Độ lệch tọa độ xuất hiện so với gốc chân (RootSocket)")]
    [SerializeField] private Vector3 rootOffset = new Vector3(0f, 0.02f, 0f);

    private HeroCombatController combatController;
    private CharacterSockets sockets;

    private static GameObject cachedDefaultPrefab;

    private void Awake()
    {
        combatController = GetComponent<HeroCombatController>();
        sockets = GetComponent<CharacterSockets>();

        EnsurePrefabLoaded();
    }

    private void OnEnable()
    {
        if (combatController != null)
        {
            combatController.OnHealed += HandleHealed;
        }
    }

    private void OnDisable()
    {
        if (combatController != null)
        {
            combatController.OnHealed -= HandleHealed;
        }
    }

    /// <summary>
    /// Xử lý mỗi khi nhân vật nhận hồi phục máu từ kỹ năng hoặc đồng đội.
    /// </summary>
    private void HandleHealed(int healAmount, HeroCombatController healer)
    {
        if (healAmount <= 0) return;

        EffectPresentationQueue.RunStaggered(this, combatController, EffectKind.Heal, effectGapSeconds, () => PlayHealVfx());
    }

    /// <summary>
    /// Kích hoạt sinh hiệu ứng hồi máu dưới chân nhân vật và tự hủy sau vfxLifetime (2s).
    /// </summary>
    public GameObject PlayHealVfx()
    {
        EnsurePrefabLoaded();

        if (healVfxPrefab == null)
        {
            Debug.LogWarning($"[HeroHealReactionView] Không tìm thấy Prefab VFX hồi máu trên {gameObject.name}!");
            return null;
        }

        // 1. Xác định tọa độ sinh VFX tại gốc chân (RootSocket)
        Vector3 spawnPos = (sockets != null ? sockets.RootPosition : transform.position) + rootOffset;

        // 2. Sinh instance VFX
        GameObject vfxInstance;
        if (followCharacter)
        {
            vfxInstance = Instantiate(healVfxPrefab, spawnPos, Quaternion.identity, transform);
        }
        else
        {
            vfxInstance = Instantiate(healVfxPrefab, spawnPos, Quaternion.identity);
        }

        // 3. Tự động xóa sạch sau đúng vfxLifetime (mặc định 2 giây)
        if (vfxInstance != null)
        {
            Destroy(vfxInstance, vfxLifetime);
        }

        return vfxInstance;
    }

    /// <summary>
    /// Đảm bảo Prefab VFX luôn sẵn sàng bằng cách fallback nạp từ Resources nếu Inspector để trống.
    /// </summary>
    private void EnsurePrefabLoaded()
    {
        if (healVfxPrefab != null) return;

        if (cachedDefaultPrefab == null)
        {
            cachedDefaultPrefab = Resources.Load<GameObject>("VFX/VFX_Heal_Aura");
            if (cachedDefaultPrefab == null)
            {
                cachedDefaultPrefab = Resources.Load<GameObject>("VFX_Heal_Aura");
            }
        }

        healVfxPrefab = cachedDefaultPrefab;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CÔNG CỤ TEST NHANH TRONG UNITY INSPECTOR
    // ─────────────────────────────────────────────────────────────────────────
    [ContextMenu("⚡ Test Phát VFX Hồi Máu (Tự Xóa Sau 2s)")]
    private void TestPlayHealVfx()
    {
        PlayHealVfx();
    }

    [ContextMenu("⚡ Test Nhận Hồi Máu (Qua CombatController - 1200 HP)")]
    private void TestReceiveHealFromController()
    {
        if (combatController != null)
        {
            combatController.ReceiveHeal(1200, combatController);
        }
    }
}
