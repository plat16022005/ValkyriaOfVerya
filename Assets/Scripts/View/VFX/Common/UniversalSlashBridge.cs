using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [View / VFX / Hero] Cầu nối đa năng quản lý vệt chém kiếm quang (Slash VFX Bridge) cho TOÀN BỘ NHÂN VẬT:
/// - Gắn script này trực tiếp lên Root GameObject của nhân vật (nơi có Animator).
/// - Nhận các Animation Event chuẩn từ Timeline:
///   + [OnAnimSlashStart]: Bắt đầu vẽ vệt kiếm.
///   + [OnAnimSlashEnd]: Dừng vẽ vệt kiếm, để vệt mờ dần.
///   + [OnAnimSlashCancel]: Xóa ngay lập tức vệt kiếm (khi bị ngắt chiêu).
/// - Hỗ trợ cả nhân vật cầm 1 kiếm lẫn 2 kiếm (Dual Wield).
/// - Tuân thủ quy chuẩn kỹ thuật .agents/rules/character_animation_and_vfx_system.md.
/// </summary>
public class UniversalSlashBridge : MonoBehaviour
{
    [Header("── 1. Danh Sách Vệt Chém (Slash Trails) ────────────")]
    [Tooltip("Danh sách các component UniversalWeaponSlashTrail (1 kiếm thì 1 trail, song kiếm thì 2 trail)")]
    [SerializeField] private List<UniversalWeaponSlashTrail> slashTrails = new List<UniversalWeaponSlashTrail>();

    [Tooltip("Tự động tìm kiếm toàn bộ UniversalWeaponSlashTrail trong phân cấp xương con nếu danh sách trống")]
    [SerializeField] private bool autoFindTrailsInHierarchy = true;

    [Header("── 2. Cấu Hình Màu Sắc Theo Chiêu Thức ─────────────")]
    [Tooltip("Bật đổi màu tự động theo từng nhát chém (Combo 1, 2, 3 hoặc Tuyệt Kỹ)")]
    [SerializeField] private bool enableSkillColorProfiles = false;

    [Serializable]
    public struct SlashColorProfile
    {
        public string profileName;
        [ColorUsage(true, true)] public Color baseAuraColor;
        [ColorUsage(true, true)] public Color coreBladeColor;
    }

    [Tooltip("Các bộ màu tùy chỉnh cho từng pha chém")]
    [SerializeField] private SlashColorProfile[] colorProfiles;

    private void Awake()
    {
        if (autoFindTrailsInHierarchy && (slashTrails == null || slashTrails.Count == 0))
        {
            AutoFindSlashTrails();
        }
    }

    [ContextMenu("⚡ Tự Động Tìm Slash Trails Trong Hierarchy")]
    public void AutoFindSlashTrails()
    {
        slashTrails.Clear();
        UniversalWeaponSlashTrail[] foundTrails = GetComponentsInChildren<UniversalWeaponSlashTrail>(true);
        slashTrails.AddRange(foundTrails);
    }

    // ─────────────────────────────────────────────────────────────────
    // CÁC ANIMATION EVENT ĐẶT TRÊN TIMELINE (ANIMATION WINDOW)
    // ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// [Animation Event] Gọi tại Frame bắt đầu vung kiếm chém.
    /// </summary>
    public void OnAnimSlashStart()
    {
        for (int i = 0; i < slashTrails.Count; i++)
        {
            if (slashTrails[i] != null)
            {
                slashTrails[i].StartSlash();
            }
        }
    }

    /// <summary>
    /// [Animation Event] Gọi tại Frame bắt đầu vung kiếm với mã định danh combo hoặc màu chiêu (0, 1, 2...).
    /// </summary>
    /// <param name="profileIndex">Chỉ số bộ màu trong Color Profiles</param>
    public void OnAnimSlashStartWithProfile(int profileIndex)
    {
        if (enableSkillColorProfiles && colorProfiles != null && profileIndex >= 0 && profileIndex < colorProfiles.Length)
        {
            SetSlashColor(colorProfiles[profileIndex].baseAuraColor, colorProfiles[profileIndex].coreBladeColor);
        }

        OnAnimSlashStart();
    }

    /// <summary>
    /// [Animation Event] Gọi tại Frame kết thúc cú chém.
    /// </summary>
    public void OnAnimSlashEnd()
    {
        for (int i = 0; i < slashTrails.Count; i++)
        {
            if (slashTrails[i] != null)
            {
                slashTrails[i].EndSlash();
            }
        }
    }

    /// <summary>
    /// [Animation Event / Code API] Hủy ngay lập tức vệt kiếm (khi bị ngắt chiêu hoặc dính khống chế).
    /// </summary>
    public void OnAnimSlashCancel()
    {
        for (int i = 0; i < slashTrails.Count; i++)
        {
            if (slashTrails[i] != null)
            {
                slashTrails[i].ClearTrail();
            }
        }
    }

    /// <summary>
    /// Ghi đè màu sắc của toàn bộ kiếm quang trong thời gian thực.
    /// </summary>
    public void SetSlashColor(Color baseColor, Color coreColor)
    {
        for (int i = 0; i < slashTrails.Count; i++)
        {
            if (slashTrails[i] != null)
            {
                slashTrails[i].ApplyColorOverride(baseColor, coreColor);
            }
        }
    }

    private void OnDisable()
    {
        OnAnimSlashCancel();
    }
}
