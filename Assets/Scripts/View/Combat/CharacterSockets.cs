using UnityEngine;

/// <summary>
/// Quản lý các điểm neo xương (Sockets) trên cơ thể nhân vật 3D để sinh hiệu ứng VFX chính xác.
/// Tuân thủ quy chuẩn kỹ thuật .agents/rules/character_animation_and_vfx_system.md (Mục 3).
/// </summary>
public class CharacterSockets : MonoBehaviour
{
    [Header("── Điểm Neo Chuẩn Dự Án ─────────────────────────")]
    [Tooltip("Đặt tại lưỡi kiếm, đầu nòng súng hoặc đầu gậy phép tay phải (Vũ khí chính)")]
    [SerializeField] private Transform weaponSocket;

    [Tooltip("Đặt tại súng phụ / vũ khí tay trái khi cầm 2 súng (Dual Wield) hoặc song kiếm")]
    [SerializeField] private Transform leftWeaponSocket;

    [Tooltip("Đặt tại xương ngực (Spine / Chest) của nhân vật (VFX trúng đòn, đạn găm, tia chém)")]
    [SerializeField] private Transform chestSocket;

    [Tooltip("Đặt tại đỉnh đầu / xương đầu (Head) của nhân vật (Dấu ấn nội tại, Choáng, Biểu cảm, Icon tích tầng)")]
    [SerializeField] private Transform headSocket;

    [Tooltip("Đặt tại gốc chân nhân vật (vòng ma pháp, nứt đất, nổ phạm vi, hào quang Aura)")]
    [SerializeField] private Transform rootSocket;

    public Transform WeaponSocket => weaponSocket != null ? weaponSocket : transform;
    public Transform LeftWeaponSocket => leftWeaponSocket != null ? leftWeaponSocket : (weaponSocket != null ? weaponSocket : transform);
    public Transform ChestSocket => chestSocket != null ? chestSocket : transform;
    public Transform HeadSocket => headSocket != null ? headSocket : (chestSocket != null ? chestSocket : transform);
    public Transform RootSocket => rootSocket != null ? rootSocket : transform;

    public Vector3 WeaponPosition => WeaponSocket.position;
    public Vector3 LeftWeaponPosition => LeftWeaponSocket.position;
    public Vector3 ChestPosition => ChestSocket.position;
    public Vector3 HeadPosition => headSocket != null ? headSocket.position : (ChestPosition + Vector3.up * 0.6f);
    public Vector3 RootPosition => RootSocket.position;

    private void Reset()
    {
        // Tự động tìm kiếm các điểm neo phổ biến trong cây phân cấp xương
        AutoFindSockets();
    }

    [ContextMenu("⚡ Tự Động Tìm Sockets Trong Hierarchy")]
    public void AutoFindSockets()
    {
        if (rootSocket == null)
        {
            rootSocket = transform;
        }

        Transform[] allChildren = GetComponentsInChildren<Transform>();
        foreach (var child in allChildren)
        {
            string lowerName = child.name.ToLower();
            if (headSocket == null && (lowerName.Contains("head") || lowerName.Contains("neck") || lowerName.Contains("face")))
            {
                headSocket = child;
            }
            else if (chestSocket == null && (lowerName.Contains("chest") || lowerName.Contains("spine") || lowerName.Contains("upperbody")))
            {
                chestSocket = child;
            }
            else if (weaponSocket == null && (lowerName.Contains("weapon_r") || lowerName.Contains("r_weapon") || lowerName.Contains("hand_r") || lowerName.Contains("r_hand") || lowerName == "weaponsocket" || lowerName == "weapon"))
            {
                weaponSocket = child;
            }
            else if (leftWeaponSocket == null && (lowerName.Contains("weapon_l") || lowerName.Contains("l_weapon") || lowerName.Contains("subweapon") || lowerName.Contains("hand_l") || lowerName.Contains("l_hand") || lowerName == "leftweaponsocket" || lowerName == "leftweapon"))
            {
                leftWeaponSocket = child;
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (weaponSocket != null) Gizmos.DrawWireSphere(weaponSocket.position, 0.08f);

        Gizmos.color = Color.magenta;
        if (leftWeaponSocket != null) Gizmos.DrawWireSphere(leftWeaponSocket.position, 0.08f);

        Gizmos.color = Color.yellow;
        if (chestSocket != null) Gizmos.DrawWireSphere(chestSocket.position, 0.1f);

        Gizmos.color = Color.green;
        if (headSocket != null) Gizmos.DrawWireSphere(headSocket.position, 0.1f);

        Gizmos.color = Color.cyan;
        if (rootSocket != null) Gizmos.DrawWireSphere(rootSocket.position, 0.12f);
    }
}
