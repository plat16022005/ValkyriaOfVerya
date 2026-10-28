using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// [Manager / VFX / Pool] Quản lý hàng đợi Object Pool và hiển thị số sát thương (Floating Damage Text) toàn cục.
/// <para>
/// Ưu điểm vượt trội:
/// 1. Tự động sinh Instance (Singleton Auto-Instantiate) nếu chưa có trong Scene.
/// 2. Hỗ trợ tự sinh Runtime Fallback: Người dùng không cần tạo Prefab trước, script vẫn tự tạo đối tượng 3D TMP chuẩn.
/// 3. Tối ưu Object Pooling: Tránh Garbage Collection (GC Alloc) trong các chuỗi đòn đánh combo nhiều thức.
/// </para>
/// </summary>
public class DamageTextManager : MonoBehaviour
{
    private static DamageTextManager instance;

    public static DamageTextManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<DamageTextManager>();
                if (instance == null)
                {
                    GameObject managerGo = new GameObject("[DamageTextManager]");
                    instance = managerGo.AddComponent<DamageTextManager>();
                    if (Application.isPlaying)
                    {
                        DontDestroyOnLoad(managerGo);
                    }
                }
            }
            return instance;
        }
    }

    [Header("── Prefab Tùy Biến (Tùy Chọn) ──────────────────────")]
    [Tooltip("Prefab FloatingDamageTextItem do bạn thiết kế trong Editor (Nếu để trống, script sẽ tự động tạo TextMeshPro dự phòng)")]
    [SerializeField] private FloatingDamageTextItem customTextPrefab;

    [Header("── Cấu Hình Object Pool ────────────────────────────")]
    [Tooltip("Số lượng chữ số khởi tạo sẵn trong bộ nhớ")]
    [SerializeField] private int initialPoolSize = 20;

    private readonly Queue<FloatingDamageTextItem> poolQueue = new();
    private Transform poolContainer;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        InitializePool();
    }

    private void InitializePool()
    {
        if (poolContainer == null)
        {
            GameObject container = new GameObject("DamageTextPool");
            container.transform.SetParent(transform);
            poolContainer = container.transform;
        }

        for (int i = 0; i < initialPoolSize; i++)
        {
            FloatingDamageTextItem item = CreateNewItem();
            item.gameObject.SetActive(false);
            poolQueue.Enqueue(item);
        }
    }

    /// <summary>
    /// Tạo mới một phần tử chữ số (ưu tiên từ Prefab, nếu không có sẽ tự khởi tạo bằng code).
    /// </summary>
    private FloatingDamageTextItem CreateNewItem()
    {
        FloatingDamageTextItem item;

        if (customTextPrefab != null)
        {
            item = Instantiate(customTextPrefab, poolContainer);
        }
        else
        {
            // Tự động tạo đối tượng 3D TextMeshPro dự phòng bằng code
            GameObject go = new GameObject("DamageTextItem_Procedural");
            go.transform.SetParent(poolContainer);

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 5.5f;
            tmp.enableWordWrapping = false;
            tmp.sortingOrder = 500;

            item = go.AddComponent<FloatingDamageTextItem>();
            item.EnsureTextMeshAttached();
        }

        return item;
    }

    /// <summary>
    /// Lấy một phần tử chữ số từ Pool (hoặc mở rộng nếu hết).
    /// </summary>
    private FloatingDamageTextItem GetItemFromPool()
    {
        FloatingDamageTextItem item = null;

        while (poolQueue.Count > 0 && item == null)
        {
            item = poolQueue.Dequeue();
        }

        if (item == null)
        {
            item = CreateNewItem();
        }

        return item;
    }

    /// <summary>
    /// Thu hồi phần tử chữ số về lại Pool khi kết thúc hoạt ảnh bay.
    /// </summary>
    private void ReturnItemToPool(FloatingDamageTextItem item)
    {
        if (item == null) return;

        item.gameObject.SetActive(false);
        if (poolContainer != null)
        {
            item.transform.SetParent(poolContainer);
        }
        poolQueue.Enqueue(item);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CÁC HÀM HIỂN THỊ SỐ SÁT THƯƠNG / HỒI MÁU (PUBLIC APIS)
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Hiển thị sát thương (Tự động nhận diện Đòn Thường hoặc Đòn Chí Mạng).
    /// </summary>
    public void ShowDamage(Vector3 worldPosition, int damageAmount, bool isCrit, Color? overrideColor = null)
    {
        if (damageAmount <= 0) return;

        FloatingDamageTextItem item = GetItemFromPool();
        DamageTextType type = isCrit ? DamageTextType.Critical : DamageTextType.Normal;
        item.Play(damageAmount.ToString(), type, worldPosition, ReturnItemToPool, overrideColor);
    }

    /// <summary>
    /// Hiển thị sát thương trực tiếp từ đối tượng DamageResult của hệ thống chiến đấu.
    /// </summary>
    public void ShowDamage(Vector3 worldPosition, DamageResult damageResult)
    {
        if (damageResult.FinalDamage <= 0) return;

        ShowDamage(worldPosition, damageResult.FinalDamage, damageResult.IsCrit,
            damageResult.HasTextColor ? damageResult.TextColor : (Color?)null);
    }

    /// <summary>
    /// Hiển thị lượng máu được hồi phục (+HP màu xanh ngọc).
    /// </summary>
    public void ShowHeal(Vector3 worldPosition, int healAmount)
    {
        if (healAmount <= 0) return;

        FloatingDamageTextItem item = GetItemFromPool();
        item.Play(healAmount.ToString(), DamageTextType.Heal, worldPosition, ReturnItemToPool);
    }

    /// <summary>
    /// Hiển thị lượng sát thương bị giáp ảo (Shield) hấp thụ.
    /// </summary>
    public void ShowShieldAbsorption(Vector3 worldPosition, int absorbedAmount)
    {
        if (absorbedAmount <= 0) return;

        FloatingDamageTextItem item = GetItemFromPool();
        item.Play(absorbedAmount.ToString(), DamageTextType.Shield, worldPosition, ReturnItemToPool);
    }

    /// <summary>
    /// Hiển thị dòng chữ tùy biến (ví dụ: MISS, DODGE, STUN...).
    /// </summary>
    public void ShowCustom(Vector3 worldPosition, string text, DamageTextType type = DamageTextType.Normal, Color? overrideColor = null)
    {
        FloatingDamageTextItem item = GetItemFromPool();
        item.Play(text, type, worldPosition, ReturnItemToPool, overrideColor);
    }

    /// <summary>
    /// Hiển thị thông báo lượt bổ sung (Extra Turn) màu vàng ánh kim rực rỡ.
    /// </summary>
    public void ShowExtraTurn(Vector3 worldPosition, string text = "LƯỢT BỔ SUNG!")
    {
        FloatingDamageTextItem item = GetItemFromPool();
        item.Play(text, DamageTextType.ExtraTurn, worldPosition, ReturnItemToPool);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // CÔNG CỤ TEST NHANH TRONG UNITY INSPECTOR
    // ─────────────────────────────────────────────────────────────────────────
    [ContextMenu("⚡ Test Sát Thương Thường (1,250)")]
    private void TestNormalDamage()
    {
        ShowDamage(Vector3.up * 1.5f, 1250, false);
    }

    [ContextMenu("💥 Test Sát Thương Chí Mạng (3,800)")]
    private void TestCritDamage()
    {
        ShowDamage(Vector3.up * 1.5f, 3800, true);
    }

    [ContextMenu("💚 Test Hồi Máu (+650)")]
    private void TestHeal()
    {
        ShowHeal(Vector3.up * 1.5f, 650);
    }
}
